using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace RR.Frontend
{
    public partial class GarageFrontend
    {
        private static readonly string[] FlashGarageOrder={"routemaster","mr_whiffy","morris","littlefoot","the_bug","the_duke","micro_machine","bandit","big_blue","the_delorean","death_ink","legendary"};
        private string previewSkin;
        public void ShowCatalog(string category,string section="cars"){filter=category;tab=section;carIndex=0;previewSkin=null;Navigate("garage");}
        public void BrowseCar(string id,string section="cars")
        {
            filter=Service.Catalog.Car(id).Premium?"premium":"original";tab=section;carIndex=Array.FindIndex(GridCars(),c=>c.id==id);previewSkin=null;ScreenName="garage";Draw();
        }
        private void Main()
        {
            var artwork = Resources.Load<Texture2D>("RRFrontend/RallyComicMain");
            var frame = Panel(page, "Crazy Race: Stunt Rush", Vector2.zero, Vector2.one, Color.clear);
            frame.GetComponent<Image>().raycastTarget = false;
            var fit = frame.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = artwork ? (float)artwork.width / artwork.height : 16f / 9f;
            if (artwork)
            {
                var background = MainMenuArtwork(frame, "Rally Comic illustration", artwork, Vector2.zero, Vector2.one);
                background.raycastTarget = false;
            }

            MainMenuBalance(frame);
            if (!string.IsNullOrEmpty(message))
                Label(frame, message, new Vector2(.43f,.20f), new Vector2(.748f,.26f), 17, TextAnchor.MiddleRight);

            var account = Panel(frame, "Home Google account", new Vector2(.760f,.168f),
                new Vector2(.974f,.283f), Color.clear);
            DrawGoogleAccount(account);

            AddMainMenuButton(frame, artwork, "PLAY", "levels", new Vector2(.052f,.016f), new Vector2(.308f,.183f));
            AddMainMenuButton(frame, artwork, "GARAGE", "garage", new Vector2(.354f,.021f), new Vector2(.552f,.158f));
            AddMainMenuButton(frame, artwork, "STORE", "store", new Vector2(.568f,.021f), new Vector2(.769f,.158f));
            AddMainMenuButton(frame, artwork, "SETTINGS", "settings", new Vector2(.784f,.021f), new Vector2(.980f,.158f));
        }

        private void MainMenuBalance(Transform frame)
        {
            var coinTexture = Resources.Load<Texture2D>("RRFrontend/RallyComicCoin");
            var coinMin = new Vector2(.740f,.909f);
            var coinMax = new Vector2(.784f,.987f);
            if (coinTexture)
            {
                var coin = MainMenuArtwork(frame, "Gold star coin", coinTexture, coinMin, coinMax);
                coin.raycastTarget = false;
            }
            else
            {
                Art(frame, assets.coinIcon, coinMin, coinMax).preserveAspect = true;
            }

            var amount = Label(frame, Service.Profile.coins.ToString("N0"),
                new Vector2(.786f,.913f), new Vector2(.938f,.982f), 30);
            amount.fontStyle = FontStyles.Bold | FontStyles.Italic;
            amount.color = new Color(1f,.955f,.81f);
            amount.outlineColor = new Color32(13, 18, 40, 255);
            amount.outlineWidth = .27f;
            amount.fontMaterial.EnableKeyword("OUTLINE_ON");
            amount.UpdateMeshPadding();
            amount.textWrappingMode = TextWrappingModes.NoWrap;
            amount.overflowMode = TextOverflowModes.Overflow;
            amount.enableAutoSizing = true;
            amount.fontSizeMax = amount.fontSize;
            amount.fontSizeMin = amount.fontSize * .55f;
        }

        private static RawImage MainMenuArtwork(Transform parent, string name, Texture2D artwork, Vector2 min, Vector2 max)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.transform.SetParent(parent, false);
            image.rectTransform.anchorMin = min;
            image.rectTransform.anchorMax = max;
            image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
            image.texture = artwork;
            return image;
        }

        private void AddMainMenuButton(Transform parent, Texture2D artwork, string title, string screen, Vector2 min, Vector2 max)
        {
            if (!artwork)
            {
                Button(title, min, max, () => Navigate(screen), parent: parent);
                return;
            }

            // The button artwork is part of the illustration. A transparent hit area
            // keeps the surrounding scenery out of the button's visual states.
            var hitArea = Panel(parent, title, min, max, Color.clear);
            var button = hitArea.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => Navigate(screen));
        }
        private Image Art(Transform parent,Sprite sprite,Vector2 min,Vector2 max)
        {
            var rt=Panel(parent,"Original Flash artwork",min,max,Color.white);var image=rt.GetComponent<Image>();image.sprite=sprite;image.raycastTarget=false;return image;
        }
        private TextMeshProUGUI CoinAmount(Transform parent,int amount,Vector2 min,Vector2 max,int size,string name="Coin price")
        {
            var row=Panel(parent,name,min,max,Color.clear);row.GetComponent<Image>().raycastTarget=false;
            var icon=Art(row,assets.coinIcon,new Vector2(0,.13f),new Vector2(.23f,.87f));icon.preserveAspect=true;icon.gameObject.name="Original gold coin icon";
            var coinRect=icon.rectTransform;coinRect.anchorMin=coinRect.anchorMax=new Vector2(.115f,.5f);coinRect.pivot=Vector2.one*.5f;coinRect.anchoredPosition=Vector2.zero;coinRect.sizeDelta=Vector2.one*(Mathf.Min(24,size)/Mathf.Max(.01f,canvas.scaleFactor));
            return Label(row,amount.ToString("N0"),new Vector2(.25f,0),Vector2.one,size);
        }
        private GarageCar[] GridCars()=>VisibleCars().OrderBy(c=>c.Premium?100+Array.IndexOf(Service.Catalog.premium_cars,c):Array.IndexOf(FlashGarageOrder,c.id)).ToArray();
        public string CarStatus(GarageCar car)
        {
            if(Service.OwnsCar(car.id))return Service.Profile.selectedCar==car.id?"EQUIPPED":"OWNED";
            return (car.Premium?!sandbox:assets.Car(car.id)?.racePrefab==null)?"LOCKED":"AVAILABLE";
        }
        private void VehicleArt(Transform parent,GarageCar car,Vector2 min,Vector2 max,string skin=null)
        {
            if (TryDrawGarageVehiclePreview(parent, car, min, max, skin))
                return;
            var a=assets.Car(car.id);var box=Panel(parent,"Vehicle artwork "+car.id,min,max,Color.clear);box.GetComponent<Image>().raycastTarget=false;
            var displayedSkin=skin??Service.SelectedSkin(car.id);var sprite=assets.PreviewSkin(car.id,displayedSkin)??a?.body;
            var modern=assets.modernVisuals?assets.modernVisuals.Car(car.id):null;

            // Garage-only: prefer the full preview PNG for original cars.
            // Never mix baked-in wheels with separate wheel sprites.
            // Race vehicles still use ModernVehicleAppearance and body-only skins.
            var composite=modern?.previews?.FirstOrDefault(p=>p.key==displayedSkin)?.sprite;
            if(composite)
            {
                var previewImage=Art(box,composite,Vector2.zero,Vector2.one);
                previewImage.preserveAspect=true;
                previewImage.gameObject.name="Garage composite preview - "+car.id+" - "+displayedSkin;
                return;
            }

            // Fallback for vehicles/skins without a complete garage preview.
            if(modern!=null&&modern.Body(displayedSkin)&&!assets.HasCompositePreview(car.id,displayedSkin))
            {
                float modernLeft=Mathf.Min(0,modern.rear.x-modern.rear.radius),modernRight=Mathf.Max(modern.width,modern.front.x+modern.front.radius);
                float modernBottom=Mathf.Max(modern.height,modern.rear.y+modern.rear.radius,modern.front.y+modern.front.radius);float modernWidth=modernRight-modernLeft,modernHeight=modernBottom;
                var modernFit=Panel(box,"Aligned Style A proportions",Vector2.zero,Vector2.one,Color.clear);modernFit.GetComponent<Image>().raycastTarget=false;
                var fit=modernFit.gameObject.AddComponent<AspectRatioFitter>();fit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;fit.aspectRatio=modernWidth/modernHeight;
                // Unity UI draws later siblings on top. Draw the body first so the wheels
                // cover the suspension and wheel openings in garage previews.
                VehiclePart(modernFit,sprite,new Vector2(-modernLeft,modernHeight-modern.height),new Vector2(modern.width-modernLeft,modernHeight),modernWidth,modernHeight);
                foreach(var pair in new[]{(modern.rear,modern.rearWheel),(modern.front,modern.frontWheel)})
                {var wheel=pair.Item1;VehiclePart(modernFit,pair.Item2,new Vector2(wheel.x-wheel.radius-modernLeft,modernHeight-wheel.y-wheel.radius),new Vector2(wheel.x+wheel.radius-modernLeft,modernHeight-wheel.y+wheel.radius),modernWidth,modernHeight);}
                return;
            }
            if(!sprite){Label(box,"ARTWORK NOT SUPPLIED",Vector2.zero,Vector2.one,18,TextAnchor.MiddleCenter);return;}
            if(a.previewIncludesWheels||assets.HasCompositePreview(car.id,displayedSkin)){Art(box,sprite,Vector2.zero,Vector2.one).preserveAspect=true;return;}
            var c=a.configuration;float left=Mathf.Min(0,c.backX,c.frontX),w=Mathf.Max(c.width,c.backX+2*c.backRadius,c.frontX+2*c.frontRadius)-left,h=Mathf.Max(c.height,c.backY+2*c.backRadius,c.frontY+2*c.frontRadius);
            var fitting=Panel(box,"Native proportions",Vector2.zero,Vector2.one,Color.clear);fitting.GetComponent<Image>().raycastTarget=false;var aspect=fitting.gameObject.AddComponent<AspectRatioFitter>();aspect.aspectMode=AspectRatioFitter.AspectMode.FitInParent;aspect.aspectRatio=w/h;
            VehiclePart(fitting,sprite,new Vector2(-left,h-c.height),new Vector2(c.width,h),w,h);
            VehiclePart(fitting,a.rearWheel,new Vector2(c.backX-left,h-c.backY-2*c.backRadius),new Vector2(c.backX-left+2*c.backRadius,h-c.backY),w,h);
            VehiclePart(fitting,a.frontWheel,new Vector2(c.frontX-left,h-c.frontY-2*c.frontRadius),new Vector2(c.frontX-left+2*c.frontRadius,h-c.frontY),w,h);
        }
        private void VehiclePart(Transform parent,Sprite sprite,Vector2 lower,Vector2 upper,float w,float h)=>Art(parent,sprite,new Vector2(lower.x/w,lower.y/h),new Vector2(upper.x/w,upper.y/h));
    }
}
