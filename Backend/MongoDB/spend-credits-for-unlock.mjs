// The caller must derive accountId from the authenticated server session.
export async function spendCreditsForUnlock({ database, accountId, catalog, carId, skinId }) {
    const car = [...catalog.original_cars, ...catalog.premium_cars].find(entry => entry.id === carId);
    const skin = skinId == null ? null : car?.skins.find(entry => entry.id === skinId);
    if (!car || (skinId != null && (!skin || skin.unlock_method !== "coins" || skin.iap_product_id)) ||
        (skinId == null && car.iap_product_id))
        throw new Error("Item is not available for credits.");

    const price = skin ? skin.price : car.price_coins;
    if (!Number.isSafeInteger(price) || price <= 0) throw new Error("Catalog price is invalid.");
    const carKey = `cars.${car.id}`;
    const itemKey = skin ? `skins.${car.id}:${skin.id}` : carKey;
    const filter = { _id: accountId, credits: { $gte: price }, [itemKey]: false };
    const applied = { [itemKey]: true, updatedAt: new Date() };
    if (skin) filter[carKey] = true;
    else applied[`skins.${car.id}:default`] = true;

    const result = await database.collection("users").updateOne(filter, {
        $inc: { credits: -price },
        $set: applied
    });
    return result.modifiedCount === 1;
}
