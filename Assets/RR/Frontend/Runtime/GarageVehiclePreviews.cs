using UnityEngine;
using UnityEngine.UI;

namespace RR.Frontend
{
    public static class GarageVehiclePreviews
    {
        public const string ResourceRoot = "RRFrontend/Garage/VehiclePreviews";

        public static Sprite Load(string carId, string skinId)
        {
            if (string.IsNullOrEmpty(carId)) return null;
            if (string.IsNullOrEmpty(skinId)) skinId = "default";
            return Resources.Load<Sprite>(ResourceRoot + "/" + carId + "/" + skinId);
        }
    }

    // Garage UI only.
    public partial class GarageFrontend
    {
        private bool TryDrawGarageVehiclePreview(Transform parent, GarageCar car, Vector2 min,
            Vector2 max, string requestedSkin)
        {
            if (car == null || Service == null) return false;

            string skinId = requestedSkin ?? Service.SelectedSkin(car.id);
            if (string.IsNullOrEmpty(skinId)) skinId = "default";

            var sprite = GarageVehiclePreviews.Load(car.id, skinId);
            if (sprite == null) return false; // Safe fallback to existing garage rendering.

            Image image = Art(parent, sprite, min, max);
            image.preserveAspect = true;
            image.gameObject.name = "Garage Vehicle Preview - " + car.id + " - " + skinId;
            return true;
        }
    }
}
