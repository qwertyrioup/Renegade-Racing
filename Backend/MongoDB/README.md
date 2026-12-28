# MongoDB account schema

The strict validator is installed on the Atlas development collection `crazyrace_dev.users`. It contains the `Example Player` test account with ID `72725f6d6f636b5f75736572`. Unity continues to use its local saves. Authentication and API implementation are separate work.

One `users` document per account:

```javascript
{
  _id: ObjectId(),
  schemaVersion: 1,
  fullName: "Example Player",
  credits: NumberLong(0),
  cars: { morris: true, /* every other catalog car: false */ },
  skins: { "morris:default": true, "morris:shadow": false /* every skin ID: boolean */ },
  createdAt: new Date(),
  updatedAt: new Date()
}
```

`fullName` is required, trimmed by the API, nonblank and at most 120 characters. Do not make names unique or use them as login identifiers. `credits` is a nonnegative integer, never a floating-point balance. Unity's existing `coins` maps to this field without changing its currency or prices.

`cars` has one boolean per car ID. `skins` has one boolean per `carId:skinId`, matching `GarageCatalog.SkinKey`. `true` means unlocked and `false` means locked. The new-account template starts with zero credits, Morris and its default skin unlocked, and every other car and skin locked. It includes the current catalog plus the original paint variants from GarageAssets. Grant the included default skin with its car. A separately unlocked skin also requires the player to own its car.

`users.schema.json` is a MongoDB `$jsonSchema` validator. It requires every catalog flag to be a boolean and rejects unknown keys, missing fields, negative credits and floating-point credit balances. When adding catalog items, update the validator through a versioned migration and backfill the new flags. The API should copy `ownership.defaults.json` when creating an account and add the name and BSON timestamps. `user.example.json` shows a complete mock document in MongoDB Extended JSON. MongoDB assigns its `_id` on insert.

The future API must derive the account ID from authentication, whitelist catalog IDs and read prices from the server catalog. Do not accept client-provided balance or ownership as authoritative. Purchases should check balance and current ownership, then debit credits and grant ownership in the same document update:

```javascript
// carId and price come from a validated server catalog, not request values.
db.users.updateOne(
  { _id: authenticatedUserId, credits: { $gte: price }, [`cars.${carId}`]: false },
  {
    $inc: { credits: -price },
    $set: { [`cars.${carId}`]: true, [`skins.${carId}:default`]: true, updatedAt: new Date() }
  }
);
// Success only if modifiedCount === 1. Skin purchases also require owning the car.
```

For migration, map local `coins` to credits, car ID lists to true flags, and skin key lists to true flags. Preserve the remaining local progression/equipment data. Local saves are not proof of purchases; account migration policy still needs to be defined. No local saves have been migrated.

## Account purchases and unlocks

`grant-verified-coin-pack.mjs` records the hashed purchase token and writes credits, paid car or skin ownership, or `entitlements.noAds` in one transaction. Create `store_purchase_receipts` before enabling the route. MongoDB's unique `_id` prevents one token from granting a second reward. `spend-credits-for-unlock.mjs` debits the server wallet and unlocks an eligible item using the trusted catalog in one conditional update.

The Android endpoints still need account authentication and Google Play verification. They must derive the account ID from a trusted session and validate the purchase state, package, product, quantity and account binding before calling the helper. Acknowledge permanent purchases and consume coin packs only after the verified database write succeeds. Do not accept guest saves as proof of earned unlocks.

The local schema now supports `entitlements.noAds`, with a default of false. Install the updated validator on the server before enabling No Ads grants. Existing accounts without that field are treated as ad-supported. This schema update and the receipt collection have not been deployed to Atlas.

To create a fresh collection, select the intended database in mongosh, change to this directory, and load `create-users.mongosh.js`. It intentionally does not replace an existing collection or its validator. No unique full-name index is needed; `_id` is the primary identifier. Add a unique authentication-subject index once an auth provider is selected.

References: [MongoDB JSON schema validation](https://www.mongodb.com/docs/manual/core/schema-validation/specify-json-schema/json-schema-tips/) and [single-document atomic updates](https://www.mongodb.com/docs/manual/core/write-operations-atomicity/).
