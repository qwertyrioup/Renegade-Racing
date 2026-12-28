using System;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RR.Frontend
{
    public partial class GarageFrontend
    {
        private static readonly Color ComicInk = new(.035f, .085f, .14f);
        private static readonly Color ComicCream = new(1f, .94f, .76f);
        private static readonly Color ComicTeal = new(.02f, .47f, .48f);
        private void Settings()
        {
            var artwork = Resources.Load<Texture2D>("RRFrontend/DesertComicSettings");
            var frame = Panel(page, "Desert Comic Settings", Vector2.zero, Vector2.one, Color.clear);
            frame.GetComponent<Image>().raycastTarget = false;
            var fit = frame.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = artwork ? (float)artwork.width / artwork.height : 16f / 9f;
            if (artwork)
                MainMenuArtwork(frame, "Illustrated Settings panel", artwork, Vector2.zero, Vector2.one).raycastTarget = false;

            AudioSwitch(frame, "MUSIC", .568f, Service.Profile.music,
                () => SetSettingsAudio(!Service.Profile.music, Service.Profile.effects));
            AudioSwitch(frame, "SOUND", .401f, Service.Profile.effects,
                () => SetSettingsAudio(Service.Profile.music, !Service.Profile.effects));

            var status = string.IsNullOrEmpty(message) && sandbox ? "BILLING SANDBOX ACTIVE" : message;
            if (!string.IsNullOrEmpty(status))
                ComicCaption(frame, status, new Vector2(.24f,.267f), new Vector2(.75f,.329f), 21, ComicInk);

            AddMainMenuButton(frame, artwork, "BACK", BackScreen(), new Vector2(.036f,.032f), new Vector2(.218f,.151f));
            var restoreMin = new Vector2(.683f,.039f);
            var restoreMax = new Vector2(.980f,.139f);
            if (artwork)
                SettingsHitArea(frame, "RESTORE PURCHASES", restoreMin, restoreMax, RestoreSettingsPurchases);
            else
                Button("RESTORE PURCHASES", restoreMin, restoreMax, RestoreSettingsPurchases, parent: frame);

            var account = Panel(frame, "Settings Google account", new Vector2(.264f,.055f),
                new Vector2(.677f,.218f), Color.clear);
            DrawGoogleAccount(account);
            if (GarageRaceInterstitials.PrivacyOptionsRequired?.Invoke() == true)
                StoreButton(frame, "AD PRIVACY", new Vector2(.774f,.845f), new Vector2(.968f,.925f),
                    ComicTeal, () => GarageRaceInterstitials.ShowPrivacyOptions?.Invoke(), 30, lightText: true);
        }

        private void DrawGoogleAccount(RectTransform account)
        {
            account.GetComponent<Image>().raycastTarget = false;
            StoreButton(account, GarageGoogleIdentity.ButtonLabel,
                new Vector2(.04f,.44f), new Vector2(.96f,1), ComicTeal,
                GarageGoogleIdentity.PressAccountButton, 35, enabled: GarageGoogleIdentity.CanPressAccountButton, lightText: true);
            var identityStatus = StorePlate(account, "Google Play Games status", Vector2.zero,
                new Vector2(1,.40f), ComicInk, accent: ComicCream);
            BriefingText(identityStatus, GarageGoogleIdentity.Status, new Vector2(.035f,0),
                new Vector2(.965f,1), 26, ComicCream).richText = false;
        }

        private void RefreshGoogleAccount()
        {
            if ((ScreenName is "main" or "settings") && canvas && canvas.gameObject.activeSelf) Draw();
        }

        private void AudioSwitch(Transform parent, string title, float y, bool on, Action toggle)
        {
            SettingsHitArea(parent, title, new Vector2(.225f, y-.061f), new Vector2(.766f, y+.061f), toggle);
            var track = ComicShape(parent, title + " switch", new Vector2(.572f, y-.045f), new Vector2(.747f, y+.045f), ComicInk);
            var fill = ComicShape(track.rectTransform, "Switch color", new Vector2(.015f,.055f), new Vector2(.985f,.945f),
                on ? ComicTeal : new Color(.25f,.30f,.37f));
            float knobX = on ? .722f : .025f;
            var knob = ComicShape(fill.rectTransform, "Switch knob outline", new Vector2(knobX,.06f), new Vector2(knobX+.253f,.94f), ComicInk);
            ComicShape(knob.rectTransform, "Switch knob", new Vector2(.055f,.055f), new Vector2(.945f,.945f), ComicCream);
            var stateMin = new Vector2(on ? .09f : .33f, .02f);
            var stateMax = new Vector2(on ? .67f : .91f, .98f);
            ComicCaption(fill.rectTransform, on ? "ON" : "OFF", stateMin, stateMax, 39, ComicCream);
        }

        private void SettingsHitArea(Transform parent, string title, Vector2 min, Vector2 max, Action action)
        {
            var hitArea = Panel(parent, title, min, max, Color.clear);
            var button = hitArea.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => action());
        }

        private TextMeshProUGUI ComicCaption(Transform parent, string text, Vector2 min, Vector2 max, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var caption = Label(parent, text, min, max, size, anchor);
            if (TMP_Settings.defaultFontAsset) caption.font = TMP_Settings.defaultFontAsset;
            caption.color = color;
            caption.fontStyle = FontStyles.Bold | FontStyles.Italic;
            caption.overflowMode = TextOverflowModes.Overflow;
            caption.fontSizeMax = caption.fontSize;
            caption.fontSizeMin = caption.fontSize * .6f;
            caption.enableAutoSizing = true;
            return caption;
        }

        private static ComicSettingsShape ComicShape(Transform parent, string name, Vector2 min, Vector2 max, Color color, float chamfer = 0f)
        {
            var shape = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(ComicSettingsShape))
                .GetComponent<ComicSettingsShape>();
            shape.transform.SetParent(parent, false);
            shape.rectTransform.anchorMin = min;
            shape.rectTransform.anchorMax = max;
            shape.rectTransform.offsetMin = shape.rectTransform.offsetMax = Vector2.zero;
            shape.Chamfer = chamfer;
            shape.color = color;
            shape.raycastTarget = false;
            return shape;
        }

        private void SetSettingsAudio(bool music, bool effects)
        {
            Service.SetAudio(music, effects, out message);
            Draw();
        }

        private void RestoreSettingsPurchases()
        {
            var billing = GetComponent<GarageGooglePlayBilling>();
            if (billing)
            {
                billing.Restore();
                message = billing.Status;
            }
            else
            {
                message = "Purchase restoration is unavailable on this device.";
            }
            Draw();
        }

#if UNITY_EDITOR
        [ContextMenu("Toggle Billing Sandbox")]
        private void ToggleSettingsSandbox()
        {
            if (!Application.isPlaying || Service == null) return;
            sandbox = !sandbox;
            if (sandbox)
            {
                mock = new GarageMockBilling("rr-editor-sandbox-v1");
                var path = Path.Combine(Application.persistentDataPath, "rr-garage-editor-sandbox-v1.json");
                Service = new GarageService(liveService.Catalog, new GarageSettings(), new GarageFileStore(path),
                    (car, skin) => assets.PreviewSkin(car, skin), mock.Verify);
            }
            else
            {
                Service = liveService;
            }
            Draw();
        }
#endif
    }

    internal sealed class ComicSettingsShape : MaskableGraphic
    {
        public float Chamfer { get; set; }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = GetPixelAdjustedRect();
            if (Chamfer > 0f)
            {
                float cut = Mathf.Min(rect.width, rect.height) * Chamfer;
                mesh.AddVert(new Vector2(rect.xMin, rect.yMin + cut), color, Vector2.zero);
                mesh.AddVert(new Vector2(rect.xMin, rect.yMax - cut), color, Vector2.zero);
                mesh.AddVert(new Vector2(rect.xMin + cut, rect.yMax), color, Vector2.zero);
                mesh.AddVert(new Vector2(rect.xMax - cut, rect.yMax), color, Vector2.zero);
                mesh.AddVert(new Vector2(rect.xMax, rect.yMax - cut), color, Vector2.zero);
                mesh.AddVert(new Vector2(rect.xMax, rect.yMin + cut), color, Vector2.zero);
                mesh.AddVert(new Vector2(rect.xMax - cut, rect.yMin), color, Vector2.zero);
                mesh.AddVert(new Vector2(rect.xMin + cut, rect.yMin), color, Vector2.zero);
                for (int vertex = 1; vertex < 7; vertex++)
                    mesh.AddTriangle(0, vertex, vertex + 1);
                return;
            }
            float radius = Mathf.Min(rect.width, rect.height) * .5f;
            const int arcSteps = 16;
            mesh.AddVert(rect.center, color, Vector2.zero);
            for (int side = 0; side < 2; side++)
            {
                float centerX = side == 0 ? rect.xMax - radius : rect.xMin + radius;
                for (int step = 0; step <= arcSteps; step++)
                {
                    float angle = (side - .5f + (float)step / arcSteps) * Mathf.PI;
                    var point = new Vector2(centerX + Mathf.Cos(angle) * radius, rect.center.y + Mathf.Sin(angle) * radius);
                    mesh.AddVert(point, color, Vector2.zero);
                }
            }
            int last = mesh.currentVertCount - 1;
            for (int vertex = 1; vertex <= last; vertex++)
                mesh.AddTriangle(0, vertex == last ? 1 : vertex + 1, vertex);
        }
    }
}
