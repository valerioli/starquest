namespace StarQuest
{
    public enum MillDrivePhase
    {
        Stalled,
        BearingAligned,
        KeySeated,
        ServiceFlagRaised,
        WedgeRemoved,
        Running
    }

    public sealed class MillDriveRepair
    {
        public MillDrivePhase Phase { get; private set; } = MillDrivePhase.Stalled;
        public bool IsRunning => Phase == MillDrivePhase.Running;

        public void Reset()
        {
            Phase = MillDrivePhase.Stalled;
        }

        public bool TryAlignBearing() => Transition(MillDrivePhase.Stalled, MillDrivePhase.BearingAligned);
        public bool TrySeatKey() => Transition(MillDrivePhase.BearingAligned, MillDrivePhase.KeySeated);
        public bool TryRaiseFlag() => Transition(MillDrivePhase.KeySeated, MillDrivePhase.ServiceFlagRaised);
        public bool TryRemoveWedge() => Transition(MillDrivePhase.ServiceFlagRaised, MillDrivePhase.WedgeRemoved);
        public bool TryCloseHatch() => Transition(MillDrivePhase.WedgeRemoved, MillDrivePhase.Running);

        private bool Transition(MillDrivePhase expected, MillDrivePhase next)
        {
            if (Phase != expected)
                return false;
            Phase = next;
            return true;
        }
    }
}
