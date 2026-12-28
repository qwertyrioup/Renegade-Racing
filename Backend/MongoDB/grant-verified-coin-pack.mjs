import { createHash } from "node:crypto";

// Call only after the backend authenticates the account and verifies the Google
// Play token, product, package, purchase state, and account binding. Never pass
// the Android request body through as a verified purchase.
export async function grantVerifiedCoinPack({ client, database, accountId, purchase, catalog }) {
    if (!catalog.coin_packs.some(entry => entry.iap_product_id === purchase.productId))
        throw new Error("Expected a verified purchase for a known coin pack.");
    return grantVerifiedStorePurchase({ client, database, accountId, purchase, catalog });
}

export async function grantVerifiedStorePurchase({ client, database, accountId, purchase, catalog }) {
    const productId = purchase.productId;
    if (!productId || purchase.state !== "PURCHASED" || typeof purchase.token !== "string" || !purchase.token.trim())
        throw new Error("Expected a verified purchase for a known store product.");
    const cars = [...catalog.original_cars, ...catalog.premium_cars];
    const pack = catalog.coin_packs.find(entry => entry.iap_product_id === productId);
    const car = cars.find(entry => entry.iap_product_id === productId);
    const skinCar = cars.find(entry => entry.skins.some(skin => skin.iap_product_id === productId));
    const noAds = catalog.no_ads?.iap_product_id === productId;
    if (!pack && !car && !skinCar && !noAds) throw new Error("Unknown store product.");
    if (pack && (!Number.isSafeInteger(pack.coins) || pack.coins <= 0)) throw new Error("Invalid coin pack.");

    const receiptId = createHash("sha256").update(purchase.token).digest("hex");
    const receipts = database.collection("store_purchase_receipts");
    const accounts = database.collection("users");
    const checkedAt = new Date();
    const account = { _id: accountId };
    const changes = { $set: { updatedAt: checkedAt } };
    if (pack) changes.$inc = { credits: pack.coins };
    else if (car) {
        changes.$set[`cars.${car.id}`] = true;
        changes.$set[`skins.${car.id}:default`] = true;
    } else if (skinCar) {
        const skin = skinCar.skins.find(entry => entry.iap_product_id === productId);
        account[`cars.${skinCar.id}`] = true;
        changes.$set[`skins.${skinCar.id}:${skin.id}`] = true;
    } else {
        changes.$set["entitlements.noAds"] = true;
    }

    function alreadyGranted(receipt) {
        if (String(receipt.accountId) !== String(accountId) || receipt.productId !== productId)
            throw new Error("Purchase token is already associated with another account or product.");
        return { granted: false, coins: receipt.coins };
    }

    try {
        return await client.withSession(session => session.withTransaction(async () => {
            const previous = await receipts.findOne({ _id: receiptId }, { session });
            if (previous) return alreadyGranted(previous);

            await receipts.insertOne({
                _id: receiptId,
                accountId,
                productId,
                coins: pack?.coins ?? 0,
                createdAt: checkedAt
            }, { session });
            const result = await accounts.updateOne(account, changes, { session });
            if (result.matchedCount !== 1) throw new Error("Account does not exist or does not own the required car.");
            return { granted: true, coins: pack?.coins ?? 0 };
        }));
    } catch (error) {
        // A concurrent delivery can win the insert after our first read.
        if (error.code !== 11000) throw error;
        const previous = await receipts.findOne({ _id: receiptId });
        if (!previous) throw error;
        return alreadyGranted(previous);
    }
}
