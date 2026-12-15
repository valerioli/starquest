using UnityEngine;

namespace StarQuest
{
    internal sealed class MillBridgeFit
    {
        internal enum Phase { Carrying, LeftEnd, Ready }

        internal Phase Current { get; private set; }
        internal float Progress { get; private set; }
        private Vector3 latchGrip;

        internal void Reset()
        {
            Current = Phase.Carrying;
            Progress = 0;
        }

        internal Pose Follow(Transform seat, Vector3 grip, Pose carried)
        {
            if (Current != Phase.Carrying && Flat(grip - latchGrip) > .14f)
                Reset();

            if (Current == Phase.Carrying)
            {
                Vector3 offset = carried.position - seat.position;
                if (Flat(offset) > .085f || offset.y < -.035f || offset.y > .115f)
                    return carried;
                latchGrip = grip;
                Current = Phase.LeftEnd;
            }

            float lowering = latchGrip.y - grip.y;
            Vector3 height = carried.position - seat.position;
            bool alreadyLow = lowering >= .006f && Mathf.Abs(height.y) <= .012f && Flat(height) <= .07f;
            Progress = alreadyLow ? 1f : Mathf.Clamp01(lowering / .044f);
            Current = Progress >= 1f ? Phase.Ready : Phase.LeftEnd;
            if (Current == Phase.Ready)
                return new Pose(seat.position, seat.rotation);

            Vector3 arm = seat.TransformVector(Vector3.right * .14f);
            float lift = Mathf.Clamp(.057f - lowering, .012f, .09f);
            float turn = Mathf.Atan2(lift, Mathf.Max(.025f, arm.magnitude * 2f)) * Mathf.Rad2Deg;
            Quaternion hinge = Quaternion.AngleAxis(turn, Vector3.Cross(arm, Vector3.up).normalized);
            return new Pose(seat.position - arm + hinge * arm, hinge * seat.rotation);
        }

        private static float Flat(Vector3 metres) => new Vector2(metres.x, metres.z).magnitude;
    }
}
