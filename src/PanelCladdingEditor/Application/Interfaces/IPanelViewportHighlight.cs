namespace PanelCladdingEditor.Application.Interfaces;

public interface IPanelViewportHighlight : IDisposable
{
    void SetTarget(uint documentRuntimeSerialNumber, Guid objectId);
    void SetCompanions(uint documentRuntimeSerialNumber, IReadOnlyCollection<Guid> objectIds);
    void SetVisible(bool visible);
}
