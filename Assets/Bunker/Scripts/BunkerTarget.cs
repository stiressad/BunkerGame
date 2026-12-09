using UnityEngine;

namespace Sever
{
    public enum TargetKind { Fuel, Generator, Note, Keypad, Door, FuelKey, FuelDoor, WallCode }

    public sealed class BunkerTarget : MonoBehaviour
    {
        public TargetKind kind;
    }
}
