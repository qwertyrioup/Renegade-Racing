using System;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace RR.Frontend
{
    // Production grants require a backend-signed entitlement. Store receipts alone are
    // never treated as proof by the garage, including after an offline restart.
    public sealed class GarageEntitlementVerifier
    {
        [Serializable] public class Entitlement { public string product, transaction, account, application, state; }
        private readonly string modulus, exponent, account, application;
        public GarageEntitlementVerifier(string modulus, string exponent, string account, string application)
        { this.modulus = modulus; this.exponent = exponent; this.account = account; this.application = application; }
        public bool Verify(PurchaseProof proof)
        {
            if (proof == null || proof.editorSandbox || string.IsNullOrEmpty(account) || string.IsNullOrEmpty(modulus)) return false;
            try
            {
                using (var rsa = RSA.Create())
                {
                    rsa.ImportParameters(new RSAParameters {Modulus = Convert.FromBase64String(modulus), Exponent = Convert.FromBase64String(exponent)});
                    if (!rsa.VerifyData(Encoding.UTF8.GetBytes(proof.payload), Convert.FromBase64String(proof.signature), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) return false;
                }
                var claim = JsonUtility.FromJson<Entitlement>(proof.payload);
                return claim.product == proof.product && claim.transaction == proof.transaction && claim.account == account &&
                    proof.account == account && claim.application == application && claim.state == "PURCHASED";
            }
            catch { return false; }
        }
    }
    public enum GaragePurchaseState { Disabled, Pending, Failed, Cancelled, Unverified, Purchased }
    // Used only by an explicitly isolated Editor sandbox. It never alters the live profile.
    public sealed class GarageMockBilling
    {
        private readonly string sandbox;
        public GarageMockBilling(string sandbox) { this.sandbox = sandbox; }
        public bool Verify(PurchaseProof proof)
        {
#if UNITY_EDITOR
            return proof != null && proof.editorSandbox && proof.account == sandbox && proof.signature == sandbox && !string.IsNullOrEmpty(sandbox);
#else
            return false;
#endif
        }
        public bool Purchase(GarageService garage, string product, GaragePurchaseState state, string transaction, out string error)
        {
            error = state.ToString();
#if UNITY_EDITOR
            if (state != GaragePurchaseState.Purchased) return false;
            var proof = new PurchaseProof { product = product, transaction = transaction, account = sandbox, signature = sandbox, editorSandbox = true };
            var pack = garage.Catalog.CoinPack(product);
            return pack != null ? garage.AcceptMockCoinPack(proof, pack, out error) : garage.AcceptPurchase(proof, out error);
#else
            return false;
#endif
        }
    }
}
