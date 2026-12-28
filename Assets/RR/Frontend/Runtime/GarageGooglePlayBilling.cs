using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Purchasing;

namespace RR.Frontend
{
    // The production seam intentionally has no default endpoint, account, token or key.
    // The authenticated backend must validate the Google purchase token and sign the
    // entitlement payload documented in GarageBilling.cs before acknowledgement.
    public sealed class GarageGooglePlayBilling : MonoBehaviour
    {
        [Serializable] private class VerificationRequest { public string product, transaction, receipt, application; }
        private StoreController controller;
        private GarageService garage;
        private GarageAssets assets;
        private string endpoint, bearer;
        private readonly Dictionary<string,Product> products = new Dictionary<string,Product>();
        private readonly HashSet<string> processing = new HashSet<string>();
        public string Status { get; private set; } = "Live billing disabled";
        public bool CanPurchase(string id) => controller != null && garage.Settings.enableProductionBilling &&
            products.TryGetValue(id, out var product) && product.availableToPurchase;
        public string LocalizedPrice(string product) => products.TryGetValue(product,out var p)?p.metadata.localizedPriceString:null;
        public static IEnumerable<ProductDefinition> ProductDefinitions(GarageCatalog catalog) =>
            catalog.Products.Select(id => new ProductDefinition(id, ProductType.NonConsumable))
                .Concat(catalog.coin_packs.Select(pack => new ProductDefinition(pack.iap_product_id, ProductType.Consumable)));
        public async void Initialize(GarageService service, GarageAssets artwork, string authenticatedHttpsEndpoint, string sessionBearer)
        {
            if (!service.Settings.enableProductionBilling || Application.platform != RuntimePlatform.Android || Application.isEditor ||
                !Uri.TryCreate(authenticatedHttpsEndpoint,UriKind.Absolute,out var uri)||uri.Scheme!="https"||string.IsNullOrEmpty(sessionBearer))return;
            garage=service;assets=artwork;endpoint=authenticatedHttpsEndpoint;bearer=sessionBearer;
            controller=new StoreController("GooglePlay");
            controller.OnPurchasePending+=Pending;
            controller.OnPurchaseFailed+=order=>Status="Purchase failed";
            controller.OnPurchaseDeferred+=order=>Status="Awaiting payment approval";
            controller.OnProductsFetchFailed+=failure=>Status="Store products unavailable";
            controller.OnPurchasesFetchFailed+=failure=>Status="Restore unavailable; cached verified ownership retained";
            controller.OnProductsFetched+=list=>{products.Clear();foreach(var p in list)products[p.definition.id]=p;Status="Store ready";controller.FetchPurchases();};
            controller.OnPurchasesFetched+=orders=>{foreach(var order in orders.ConfirmedOrders)StartCoroutine(Verify(order,null));foreach(var order in orders.PendingOrders)Pending(order);};
            // Coin packs need an account wallet that grants and records each purchase before it is consumed.
            try {await controller.Connect();controller.FetchProducts(ProductDefinitions(service.Catalog).Where(p=>p.type==ProductType.NonConsumable).ToList());}
            catch(Exception e){Status="Store connection failed";Debug.LogWarning(e.Message);}
        }
        public bool Purchase(string id)
        {
            if (!CanPurchase(id) || (id == garage.Catalog.no_ads?.iap_product_id && garage.OwnsNoAds)) return false;
            var product = products[id];
            var car=garage.Catalog.Cars.FirstOrDefault(c=>c.iap_product_id==id);
            if(car!=null&&(garage.OwnsCar(car.id)||assets.Car(car.id)?.racePrefab==null))return false;
            var owner=garage.Catalog.Cars.FirstOrDefault(c=>c.skins.Any(s=>s.iap_product_id==id));
            if(owner!=null){var skin=owner.skins.First(s=>s.iap_product_id==id);if(!garage.OwnsCar(owner.id)||garage.OwnsSkin(owner.id,skin.id)||!assets.Skin(owner.id,skin.id))return false;}
            if(id==garage.Catalog.premium_bundle.iap_product_id&&garage.Catalog.premium_cars.Any(c=>assets.Car(c.id)?.racePrefab==null))return false;
            controller.PurchaseProduct(product);Status="Awaiting store payment";return true;
        }
        public void Restore(){if(controller!=null)controller.FetchPurchases();}
        private void Pending(PendingOrder order){Status="Verifying purchase";StartCoroutine(Verify(order,order));}
        private IEnumerator Verify(Order order,PendingOrder pending)
        {
            var items=order.CartOrdered.Items();
            if(items.Count!=1||string.IsNullOrEmpty(order.Info.TransactionID))yield break;
            string product=items[0].Product.definition.id,transaction=order.Info.TransactionID;
            if(!garage.Catalog.Products.Contains(product)||!processing.Add(transaction))yield break;
            var request=new VerificationRequest{product=product,transaction=transaction,receipt=order.Info.Receipt,application=Application.identifier};
            using(var http=new UnityWebRequest(endpoint,"POST"))
            {
                http.uploadHandler=new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(request)));http.downloadHandler=new DownloadHandlerBuffer();
                http.SetRequestHeader("Content-Type","application/json");http.SetRequestHeader("Authorization","Bearer "+bearer);http.timeout=25;
                yield return http.SendWebRequest();
                if(http.result==UnityWebRequest.Result.Success)
                {
                    PurchaseProof proof=null;try{proof=JsonUtility.FromJson<PurchaseProof>(http.downloadHandler.text);}catch(Exception){ }
                    bool valid=proof!=null&&proof.product==product&&proof.transaction==transaction;
                    bool already=garage.VerifiedTransaction(product,transaction);
                    if(valid&&(garage.AcceptPurchase(proof,out _)||already))
                    {if(pending!=null)controller.ConfirmPurchase(pending);Status="Verified ownership saved";}
                    else Status="Entitlement verification failed; purchase remains unacknowledged";
                }
                else Status="Verification pending; retry with Restore when connected";
            }
            processing.Remove(transaction);
        }
    }
}
