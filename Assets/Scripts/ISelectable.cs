using UnityEngine;

namespace AnatomyAtlas
{
    /// <summary>
    /// Anything the user can hover, select and inspect.
    /// Kept independent of the input method so the same objects work with
    /// mouse (desktop) today and VR controllers later.
    /// </summary>
    public interface ISelectable
    {
        string DisplayName { get; }
        string BodySystem { get; }
        string Description { get; }
        Transform Transform { get; }
        void SetHighlighted(bool on);
    }
}
