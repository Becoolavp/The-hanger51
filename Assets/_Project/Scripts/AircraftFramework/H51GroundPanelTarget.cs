using UnityEngine;

namespace Hanger51.AircraftFramework
{
    public sealed class H51GroundPanelTarget : MonoBehaviour
    {
        [SerializeField] private H51GroundAccessPanel panel;
        public H51GroundAccessPanel Panel=>panel;
        public void Configure(H51GroundAccessPanel value){panel=value;}
    }
}
