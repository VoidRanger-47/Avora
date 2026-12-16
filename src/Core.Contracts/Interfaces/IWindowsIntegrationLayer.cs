using WinPersonalization.Core.Models;

namespace WinPersonalization.Core.Interfaces;

/// <summary>
/// Module 10: Windows Integration Layer — read-only inspection in Phase 1; safe reversible application in Phase 4.
/// </summary>
public interface IWindowsIntegrationLayer
{
    Task<WindowsEnvironmentSnapshot> ReadEnvironmentAsync(CancellationToken cancellationToken = default);
    IReadOnlyList<CapabilityDescriptor> GetWindowsCapabilitySupportMatrix(WindowsEnvironmentSnapshot snapshot);
}
