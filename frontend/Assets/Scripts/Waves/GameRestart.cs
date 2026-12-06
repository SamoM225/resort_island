using System;

namespace ResortIsland.Waves
{
    public sealed class GameRestart
    {
        private readonly Action clearWaveProgress;
        private readonly Action resetEconomy;
        private readonly Action resetResort;
        private readonly Action save;
        private readonly Action reloadScene;
        private bool running;

        public GameRestart(Action clearWaveProgress, Action resetEconomy, Action resetResort, Action save, Action reloadScene)
        {
            this.clearWaveProgress = clearWaveProgress ?? throw new ArgumentNullException(nameof(clearWaveProgress));
            this.resetEconomy = resetEconomy ?? throw new ArgumentNullException(nameof(resetEconomy));
            this.resetResort = resetResort ?? throw new ArgumentNullException(nameof(resetResort));
            this.save = save ?? throw new ArgumentNullException(nameof(save));
            this.reloadScene = reloadScene ?? throw new ArgumentNullException(nameof(reloadScene));
        }

        public void Run()
        {
            if (running)
                return;

            running = true;
            clearWaveProgress();
            resetEconomy();
            resetResort();
            save();
            reloadScene();
        }
    }
}