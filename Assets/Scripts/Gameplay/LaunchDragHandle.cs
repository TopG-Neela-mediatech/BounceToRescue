using UnityEngine;
using UnityEngine.EventSystems;

namespace tmkoc.bouncetorescue
{
    /// <summary>Full-course transparent touch area: press on / near the ball, drag back, release to launch (the only control).</summary>
    public class LaunchDragHandle : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField] private BounceMissionController mission;

        public void OnPointerDown(PointerEventData e) => mission.OnPointerDown(e.position, e.pressEventCamera, e.pointerId);
        public void OnDrag(PointerEventData e) => mission.OnPointerDrag(e.position, e.pressEventCamera, e.pointerId);
        public void OnPointerUp(PointerEventData e) => mission.OnPointerUp(e.pointerId);
    }
}
