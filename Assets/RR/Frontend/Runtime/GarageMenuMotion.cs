using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace RR.Frontend
{
    public sealed class GarageMapHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public System.Action enter, leave;
        public void OnPointerEnter(PointerEventData data) => enter?.Invoke();
        public void OnPointerExit(PointerEventData data) => leave?.Invoke();
    }

    // All motion is local to menu art and uses real time while races are paused.
    public sealed class GarageMenuMotion : MonoBehaviour
    {
        public enum Motion { Snow, Drift, Banner, MissionLight, Stunt, Traffic }
        public Motion motion;
        public float phase;
        private RectTransform rect;
        private Vector2 origin;
        private Graphic graphic;
        private Color color;
        private float startedAt;
        private CanvasGroup visibility;
        private void Start()
        {
            rect = (RectTransform)transform;
            origin = rect.anchoredPosition;
            startedAt = Time.unscaledTime;
            if(motion==Motion.Traffic)
            { visibility=gameObject.AddComponent<CanvasGroup>(); visibility.blocksRaycasts=false; visibility.interactable=false; }
            graphic = GetComponent<Graphic>();
            if (graphic) color = graphic.color;
        }
        private void Update()
        {
            if (!rect) return;
            float time = Time.unscaledTime + phase;
            switch (motion)
            {
                case Motion.Snow:
                    rect.anchorMin = rect.anchorMax = new Vector2(
                        Mathf.Repeat(phase * .173f - time * .009f, 1),
                        1 - Mathf.Repeat(time * .12f + phase * .23f, 1));
                    break;
                case Motion.Drift:
                    rect.anchoredPosition = origin + new Vector2(Mathf.Sin(time * .18f) * 2, 0);
                    break;
                case Motion.Traffic:
                    float trafficTime=Mathf.Repeat(Time.unscaledTime-startedAt-phase,24);
                    bool visible=trafficTime<8;
                    visibility.alpha=visible?1:0;
                    if (!visible) break;
                    float progress=trafficTime/8;
                    float jump=Mathf.Clamp01((progress-.13f)/.72f);
                    float height=4*jump*(1-jump)*74;
                    float direction=((int)(phase/2)%2==0)?-1:1;
                    float rotations=((int)(phase/2)%3==0)?2:1;
                    float parentWidth=((RectTransform)rect.parent).rect.width;
                    rect.anchoredPosition=origin+new Vector2(Mathf.Lerp(-parentWidth*.65f,parentWidth*.65f,progress),height);
                    rect.localRotation=Quaternion.Euler(0,0,direction*rotations*360*Mathf.SmoothStep(0,1,jump));
                    float settle=Mathf.Clamp01((progress-.85f)/.04f);
                    float compression=jump>=1?Mathf.Sin(settle*Mathf.PI)*.08f:0;
                    rect.localScale=new Vector3(1+compression,1-compression,1);
                    break;
                case Motion.Stunt:
                    float cycle = Mathf.Repeat(Time.unscaledTime - startedAt, 8);
                    float launch = cycle < 3 ? .5f : 3.6f;
                    float duration = cycle < 3 ? 1.9f : 2.5f;
                    float flight = Mathf.Clamp01((cycle-launch)/duration);
                    float arc = 4 * flight * (1-flight);
                    float turns = cycle < 3 ? -1 : 2;
                    // Complete each rotation upright, then settle before the next jump.
                    rect.anchoredPosition = origin + new Vector2(Mathf.Sin(flight*Mathf.PI*2)*24,arc*72);
                    rect.localRotation = Quaternion.Euler(0,0,turns*360*Mathf.SmoothStep(0,1,flight));
                    float landing = Mathf.Clamp01((cycle-launch-duration)/.22f);
                    float squash = flight >= 1 ? Mathf.Sin(landing*Mathf.PI)*.08f : 0;
                    rect.localScale = new Vector3(1+squash,1-squash,1);
                    break;
                case Motion.Banner:
                    rect.anchoredPosition = origin + Vector2.up * (2 + Mathf.Sin(time * 4) * 2);
                    break;
                case Motion.MissionLight:
                    if (graphic)
                        graphic.color = new Color(color.r,color.g,color.b,.65f + .35f * Mathf.Abs(Mathf.Sin(time * 3)));
                    break;
            }
        }
    }

}
