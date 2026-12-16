namespace WinPersonalization.Core.Models;

public enum IntegrationTier
{
    /// <summary>Supported through official documented Win32, COM, or WinRT APIs.</summary>
    OfficialApi,

    /// <summary>User-scoped HKCU registry + shell broadcast; reversible without admin rights.</summary>
    RegistryShell,

    /// <summary>Preview simulation only in core app; requires optional external integration or unsupported by OS.</summary>
    SimulatedOnly
}

public enum PhaseImplementationStatus
{
    ImplementedPhase1,
    PreviewOnlyPhase1,
    PlannedPhase2,
    PlannedPhase4,
    PlannedPhase5,
    PlannedPhase6,
    PlannedPhase7,
    Implemented
}

public sealed record CapabilityDescriptor(
    string Id,
    string Name,
    string Category,
    IntegrationTier Tier,
    PhaseImplementationStatus Status,
    string ApiMechanism,
    string LimitationNote,
    bool IsSupportedOnCurrentOs = true);
