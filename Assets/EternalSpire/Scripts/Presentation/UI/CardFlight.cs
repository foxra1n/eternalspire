using UnityEngine;

namespace EternalSpire.Presentation
{
    internal sealed class CardFlight : MonoBehaviour
    {
        private RectTransform visual;
        private CanvasGroup alpha;
        private RectTransform destination;
        private Vector2 origin;
        private Vector2 end;
        private float duration;
        private float age;

        public static void Depart(RectTransform layer, RectTransform face, RectTransform destination, float delay)
        {
            var ghost = Instantiate(face, layer, false);
            ghost.name = "CardFlight";
            UiKit.Center(ghost, 0, face.rect.width, face.rect.height);
            ghost.localRotation = Quaternion.Inverse(layer.rotation) * face.rotation;
            var flight = ghost.gameObject.AddComponent<CardFlight>();
            flight.visual = ghost;
            flight.alpha = ghost.gameObject.AddComponent<CanvasGroup>();
            flight.alpha.blocksRaycasts = flight.alpha.interactable = false;
            flight.destination = destination;
            flight.origin = layer.InverseTransformPoint(face.position);
            flight.end = layer.InverseTransformPoint(destination.position);
            flight.duration = 0.29f;
            flight.age = -delay;
            ghost.anchoredPosition = flight.origin;
        }

        private void Update()
        {
            age += Time.unscaledDeltaTime;
            if (age < 0)
                return;
            if (age >= duration || !destination)
            {
                Destroy(gameObject);
                return;
            }
            float t = UiMotion.EaseOut(age / duration);
            visual.anchoredPosition = Vector2.Lerp(origin, end, t) + Vector2.up * (Mathf.Sin(t * Mathf.PI) * 24);
            visual.localScale = Vector3.one * Mathf.Lerp(1f, 0.29f, t);
            visual.localRotation = Quaternion.Slerp(visual.localRotation, Quaternion.identity, t);
            alpha.alpha = Mathf.Lerp(1, 0.22f, t * t);
        }
    }
}
