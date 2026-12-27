using System;

namespace ResortIsland.Tutorial
{
    /// Shows a tutorial step. The default is the code-built TutorialView; a nicer one only has to do this.
    public interface ITutorialView : IDisposable
    {
        /// Shows the step; acknowledge is called when the player taps its button (acknowledge steps).
        void Show(TutorialStep step, Action acknowledge);
        void Hide();
    }
}
