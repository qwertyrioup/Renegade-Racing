using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace RR.Frontend
{
    // Runtime artwork only: never writes any body, collider, joint, replay or scene data.
    public sealed class ModernVehicleAppearance:MonoBehaviour
    {
        public ModernVehicleVisual Visual {get;private set;}
        public string Skin {get;private set;}
        public MeshRenderer BodyRenderer {get;private set;}
        public SpriteRenderer RearRenderer {get;private set;}
        public SpriteRenderer FrontRenderer {get;private set;}
        public RRVehicleController Player {get;private set;}
        private RRReplayGhost ghost;private Mesh mesh;private Sprite sprite;private MaterialPropertyBlock properties;
        private ModernVehicleVisualCatalog catalog;private Transform body,rear,front;private Vector2 rc,fc;private float rr,fr;
        // Fitted to the alpha boundaries of the two cutouts in all six Routemaster body skins.
        private static readonly ArtWheelArch RoutemasterRearArch =
            new ArtWheelArch { x = 204.82f, y = 491.29f, radius = 83.81f };
        private static readonly ArtWheelArch RoutemasterFrontArch =
            new ArtWheelArch { x = 714.20f, y = 490.39f, radius = 82.90f };
        // These are the actual wheel-arch alpha cutouts in the 960x469 Death Ink race body.
        // Keep the player's tuned catalog arches untouched; only replay/AI cars use these.
        private static readonly ArtWheelArch DeathInkAiRearArch =
            new ArtWheelArch { x = 223.325f, y = 370.863f, radius = 91.069f };
        private static readonly ArtWheelArch DeathInkAiFrontArch =
            new ArtWheelArch { x = 684.973f, y = 379.407f, radius = 95.915f };
        private ArtWheelArch rearArtArch, frontArtArch;
        private readonly List<(Renderer,bool)> originals=new List<(Renderer,bool)>();
        public static bool Apply(RRVehicleController p,GarageAssets assets,string id,string skin)
        {
            var catalog=ModernVehicleVisualCatalog.Load();var visual=catalog?catalog.Car(id):null;
            if(visual==null||!visual.Body(skin))return false;
            var view=p.GetComponent<ModernVehicleAppearance>();if(!view)view=p.gameObject.AddComponent<ModernVehicleAppearance>();
            if(view.Visual==null)view.Setup(catalog,visual,p,null);
            view.SetSkin(skin);return true;
        }
        private void Hide(Renderer r)
        {if(!r)return;originals.Add((r,r.enabled));r.enabled=false;}
        private void Setup(ModernVehicleVisualCatalog database,ModernVehicleVisual visual,RRVehicleController p,RRReplayGhost replay)
        {
            catalog=database;Visual=visual;Player=p;ghost=replay;
            if(p)
            {
                body=p.body.transform;rear=p.rear.Body.transform;front=p.front.Body.transform;
                rc=p.rear.anchor;fc=p.front.anchor;rr=p.rear.collider.radius;fr=p.front.collider.radius;
            }
            else
            {
                body=replay.transform;rear=replay.rearWheel;front=replay.frontWheel;
                rr=replay.recording?replay.rearRadius/100:replay.rearRadius;fr=replay.recording?replay.frontRadius/100:replay.frontRadius;
                if (string.Equals(visual.id, "death_ink", StringComparison.OrdinalIgnoreCase))
                {
                    // Original AI scenes can use different wheel anchors and root scales.
                    // Fit the cosmetic mesh against each replay's original *rest* anchors,
                    // not the shared player GarageAssets configuration or animated wheel positions.
                    // Transform through each wheel's parent to also support nested wheel objects.
                    rc = body.InverseTransformPoint(rear.parent.TransformPoint(replay.RearRestLocalPosition));
                    fc = body.InverseTransformPoint(front.parent.TransformPoint(replay.FrontRestLocalPosition));
#if UNITY_EDITOR
                    Debug.Log($"[DeathInk-AI-Fit-v2] {replay.name}: rear={rc}, front={fc}, rootScale={body.localScale}", replay);
#endif
                }
                else
                {
                    // Preserve every other car's original replay visual fit.
                    var cfg = Resources.Load<GarageAssets>("RRFrontend/GarageAssets").Car(visual.id).configuration;
                    rc = new Vector2((cfg.backX + cfg.backRadius - cfg.width / 2f) / 100f,
                                     (cfg.height / 2f - cfg.backY - cfg.backRadius) / 100f);
                    fc = new Vector2((cfg.frontX + cfg.frontRadius - cfg.width / 2f) / 100f,
                                     (cfg.height / 2f - cfg.frontY - cfg.frontRadius) / 100f);
                }
            }
            // Use one measured Routemaster fit in every race scene.  The old
            // level-number branch left Level 1 on stale anchors, so its wheels
            // visibly sat outside the body even though later levels were fixed.
            bool deathInkReplay = !p && string.Equals(visual.id, "death_ink", StringComparison.OrdinalIgnoreCase);
            rearArtArch = visual.id == "routemaster" ? RoutemasterRearArch :
                deathInkReplay ? DeathInkAiRearArch : visual.rear;
            frontArtArch = visual.id == "routemaster" ? RoutemasterFrontArch :
                deathInkReplay ? DeathInkAiFrontArch : visual.front;

            var oldBody=body.GetComponentsInChildren<SpriteRenderer>(true).Where(r=>!r.transform.IsChildOf(rear)&&!r.transform.IsChildOf(front)&&!r.name.Contains("turbo",StringComparison.OrdinalIgnoreCase)).OrderByDescending(r=>r.enabled).FirstOrDefault();
            int bodyOrder=oldBody?oldBody.sortingOrder:(p?30:0);int layer=oldBody?oldBody.sortingLayerID:0;
            var flame=p?p.GetComponent<RRVehicleEffects>()?.turboFlame:null;
            foreach(var r in body.GetComponentsInChildren<SpriteRenderer>(true))
                if(!r.transform.IsChildOf(rear)&&!r.transform.IsChildOf(front)&&r!=flame&&!r.name.Contains("turbo",StringComparison.OrdinalIgnoreCase))Hide(r);
            var art=new GameObject("Style A aligned body",typeof(MeshFilter),typeof(MeshRenderer));art.transform.SetParent(body,false);BodyRenderer=art.GetComponent<MeshRenderer>();
            BodyRenderer.sharedMaterial=catalog.bodyMaterial;BodyRenderer.sortingOrder=bodyOrder+2;BodyRenderer.sortingLayerID=layer;
            mesh=new Mesh{name="Style A cosmetic body mesh"};art.GetComponent<MeshFilter>().sharedMesh=mesh;
           // Littlefoot (car5): render both wheels in front of the body/suspension.
// All other vehicles retain their original sorting order.
int wheelOrder = bodyOrder +
    (string.Equals(visual.bodyGfx, "car5", StringComparison.OrdinalIgnoreCase) ? 3 : 1);

RearRenderer = Wheel(rear, visual.rearWheel, rr, wheelOrder, layer, deathInkReplay, true);
FrontRenderer = Wheel(front, visual.frontWheel, fr, wheelOrder, layer, deathInkReplay, false);
            properties=new MaterialPropertyBlock();SetSkin("default");
        }
        private SpriteRenderer Wheel(Transform parent, Sprite art, float radius, int order, int layer,
            bool deathInkReplay = false, bool rearWheel = false)
        {
            foreach (var old in parent.GetComponentsInChildren<SpriteRenderer>(true)) Hide(old);

            // RRReplayGhost rotates wheel.GetChild(0): keep this transform at child zero.
            var rotor = new GameObject("Style A aligned wheel");
            rotor.transform.SetParent(parent, false);
            rotor.transform.SetSiblingIndex(0);

            // The original Death Ink wheel bindings contain substantial transparent padding.
            // Their Sprite.rect values are 280x312/309, but both visible tyres are 188x187.
            // Fit ONLY replay/AI art by the visible tyre diameter, without changing physics.
            // A future properly cropped 188x187 sprite automatically takes the normal path.
            bool needsInkCropFit = deathInkReplay && art.rect.width >= 250f && art.rect.height >= 280f;
            GameObject renderObject = rotor;
            if (needsInkCropFit)
            {
                // Offset the sprite *inside* the spinning rotor. This keeps the visible
                // tyre centre fixed while RRReplayGhost rotates wheel child zero.
                renderObject = new GameObject("Centred Death Ink tyre sprite");
                renderObject.transform.SetParent(rotor.transform, false);
                const float visibleWidthPixels = 188f;
                const float visibleHeightPixels = 187f;
                float sx = (2f * radius / art.bounds.size.x) * (art.rect.width / visibleWidthPixels);
                float sy = (2f * radius / art.bounds.size.y) * (art.rect.height / visibleHeightPixels);
                renderObject.transform.localScale = new Vector3(sx, sy, 1f);
                float alphaOffsetPixels = rearWheel ? 3.5f : 4f;
                renderObject.transform.localPosition = new Vector3(0f,
                    -alphaOffsetPixels * (2f * radius / visibleHeightPixels), 0f);
            }
            else
            {
                rotor.transform.localScale = new Vector3(
                    2f * radius / art.bounds.size.x,
                    2f * radius / art.bounds.size.y,
                    1f);
            }

            var renderer = renderObject.AddComponent<SpriteRenderer>();
            renderer.sprite = art;
            renderer.sortingOrder = order;
            renderer.sortingLayerID = layer;
            return renderer;
        }
        public void SetSkin(string key)
        {
            var image=Visual.Body(key);if(!image||image==sprite)return;Skin=key;sprite=image;
            var xs = new List<float>
            {
                0, rearArtArch.x - rearArtArch.radius, rearArtArch.x, rearArtArch.x + rearArtArch.radius,
                frontArtArch.x - frontArtArch.radius, frontArtArch.x, frontArtArch.x + frontArtArch.radius,
                Visual.width
            };
            xs=xs.Distinct().OrderBy(x=>x).ToList();var vertices=new Vector3[xs.Count*2];var uv=new Vector2[vertices.Length];var triangles=new int[(xs.Count-1)*6];var colors=new Color[vertices.Length];
            for(int i=0;i<xs.Count;i++)for(int j=0;j<2;j++)
            {
                int k=i*2+j;float y=j*Visual.height;vertices[k]=ModernVehicleVisual.Map(new Vector2(xs[i],y),rc,fc,rr,fr,rearArtArch,frontArtArch);
                // Each body skin fills its own texture. Wheel arch coordinates stay in source pixels.
                uv[k] = new Vector2(xs[i] / Visual.width, 1f - y / Visual.height);
                colors[k] = Color.white;
            }
            for(int i=0;i<xs.Count-1;i++){int k=i*6,v=i*2;triangles[k]=v;triangles[k+1]=v+1;triangles[k+2]=v+2;triangles[k+3]=v+2;triangles[k+4]=v+1;triangles[k+5]=v+3;}
            mesh.Clear();mesh.vertices=vertices;mesh.uv=uv;mesh.colors=colors;mesh.triangles=triangles;mesh.RecalculateBounds();
            properties.SetTexture("_MainTex",image.texture);BodyRenderer.SetPropertyBlock(properties);
            if (Visual.id == "big_blue")
            {
                // Roof lightbar coordinates on the shared 960 x 418 gameplay body and its skins.
                Vector2 red = BodyPoint(509f, 42f);
                Vector2 blue = BodyPoint(403f, 42f);
                if (Player)
                    Player.GetComponent<RRVehicleEffects>()?.SetPoliceLightAnchors(red, blue,
                        BodyRenderer.sortingLayerID, BodyRenderer.sortingOrder);
                else if (ghost)
                    ghost.SetPoliceLightAnchors(red, blue, BodyRenderer.sortingLayerID, BodyRenderer.sortingOrder);
            }
        }

        private Vector2 BodyPoint(float x, float y) =>
            ModernVehicleVisual.Map(new Vector2(x, y), rc, fc, rr, fr, rearArtArch, frontArtArch);
        private void OnDestroy(){if(mesh)Destroy(mesh);}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Bootstrap()
        {if(!UnityEngine.Object.FindFirstObjectByType<ModernVehicleAppearanceLoader>())new GameObject("Modern vehicle cosmetic loader").AddComponent<ModernVehicleAppearanceLoader>();}
        internal static void InstallScene()
        {
            var database=ModernVehicleVisualCatalog.Load();if(!database)return;
            foreach(var p in UnityEngine.Object.FindObjectsByType<RRVehicleController>(FindObjectsSortMode.None))
            {
                if(p.GetComponent<ModernVehicleAppearance>())continue;var visual=database.Car(p.car.bodyGfx);if(visual==null)continue;
                string skin="default";var service=GarageFrontend.Instance?GarageFrontend.Instance.Service:null;
                if(service!=null&&service.Profile.selectedCar==visual.id){var selected=service.SelectedSkin(visual.id);if(service.OwnsSkin(visual.id,selected))skin=selected;}
                Apply(p,null,visual.id,skin);
            }
            foreach(var replay in UnityEngine.Object.FindObjectsByType<RRReplayGhost>(FindObjectsSortMode.None))
            {
                if(!replay.rearWheel || !replay.frontWheel || replay.GetComponent<ModernVehicleAppearance>()) continue;
                ModernVehicleVisual visual;
                if(replay.recording){var data=JsonUtility.FromJson<RRReplayData>(replay.recording.text);visual=database.cars.FirstOrDefault(c=>c.carType==data.carType);}
                else {var images=replay.GetComponentsInChildren<SpriteRenderer>(true);visual=database.cars.FirstOrDefault(c=>images.Any(r=>r.name=="Body - "+c.bodyGfx));}
                if(visual==null)continue;
                var view=replay.gameObject.AddComponent<ModernVehicleAppearance>();view.Setup(database,visual,null,replay);
            }
        }
    }
    public sealed class ModernVehicleAppearanceLoader:MonoBehaviour
    {
        private float next;
        void Awake(){DontDestroyOnLoad(gameObject);SceneManager.sceneLoaded+=Loaded;}
        void OnDestroy(){SceneManager.sceneLoaded-=Loaded;}
        void Loaded(Scene s,LoadSceneMode m){ModernVehicleAppearance.InstallScene();}
        void Update(){if(Time.unscaledTime<next)return;next=Time.unscaledTime+.25f;ModernVehicleAppearance.InstallScene();}
    }
}
