using UnityEngine;

namespace AnatomyAtlas
{
    /// <summary>
    /// Anything the user can hover, select and inspect (an organ or one of its parts).
    /// Kept independent of the input method so the same objects work with
    /// mouse (desktop) today and VR controllers later.
    /// </summary>
    public interface ISelectable
    {
        string DisplayName { get; }
        string BodySystem { get; }
        string Description { get; }
        /// <summary>Name of the parent structure (empty for top-level organs).</summary>
        string PartOf { get; }
        Transform Transform { get; }
        void SetHighlighted(bool on);
    }
}
