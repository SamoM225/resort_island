using System;

namespace ResortIsland.Waves
{
    public sealed class RushOffer : IDisposable
    {
        private readonly IGameState state;
        private readonly WaveRush rush;
        private readonly IRushOfferView view;
        private readonly IRushActions actions;
        private readonly Action<string> toast;

        public RushOffer(IGameState state, WaveRush rush, IRushOfferView view, IRushActions actions, Action<string> toast)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.rush = rush ?? throw new ArgumentNullException(nameof(rush));
            this.view = view ?? throw new ArgumentNullException(nameof(view));
            this.actions = actions ?? throw new ArgumentNullException(nameof(actions));
            this.toast = toast ?? (_ => { });

            rush.Started += OnStarted;
            state.Changed += OnStateChanged;
            view.MoveWorkerChosen += OnMoveWorker;
            view.UseEnergyChosen += OnUseEnergy;
            view.IgnoreChosen += OnIgnore;
            view.Hide();
        }

        public void Dispose()
        {
            rush.Started -= OnStarted;
            state.Changed -= OnStateChanged;
            view.MoveWorkerChosen -= OnMoveWorker;
            view.UseEnergyChosen -= OnUseEnergy;
            view.IgnoreChosen -= OnIgnore;
        }

        private void OnStarted(RushTarget target) => view.Show(actions.BuildingName(target), rush.Units, actions.EnergyCost);

        private void OnStateChanged(GameState current)
        {
            if (current != GameState.WaveActive)
                view.Hide();
        }

        private void OnMoveWorker() => Try(actions.MoveWorkerTo);

        private void OnUseEnergy() => Try(actions.UseEnergy);

        private void OnIgnore()
        {
            if (!rush.IsOffered)
                return;

            rush.Answer();
            view.Hide();
        }

        private void Try(Func<RushTarget, string> action)
        {
            if (!rush.IsOffered)
                return;

            string problem = action(rush.Target);
            if (problem != null)
            {
                toast(problem);
                return;
            }

            rush.Answer();
            view.Hide();
        }
    }
}
