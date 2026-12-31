using DrakiaXYZ.BigBrain.Brains;
using EFT;
using FPVDroneModClient.Bots.Logic;
using FPVDroneModClient.Bots.Pmc;

namespace FPVDroneModClient.Bots.Layers
{
    // Holds a PMC at his strike drone (docs/pmc-strike-drones.md). Above SAIN's layers (85 and down), below this mod's
    // DroneCombatLayer (9999), so an enemy drone still moves him.
    public class PmcPilotLayer : CustomLayer
    {
        public const int LayerPriority = 90;

        private readonly PmcDronePilot _pilot;

        public PmcPilotLayer(BotOwner botOwner, int priority) : base(botOwner, priority)
        {
            _pilot = PmcDronePilot.Of(botOwner);
        }

        public override string GetName() => "PmcPilotLayer";

        public override bool IsActive() => _pilot && _pilot.WantsControl && !BotOwner.IsDead;

        public override Action GetNextAction() => new Action(typeof(PmcPilotAction), "FlyingDrone");

        public override bool IsCurrentActionEnding() => CurrentAction?.Type != typeof(PmcPilotAction);
    }
}
