using AI.Scanning;
using Substrate.Services.Units;
using Substrate.Services.Objectives;
using Substrate.Sessions;
using Ships;
using Substrate.Sectors.Activation;

namespace Substrate.Sectors.Elements
{
    /// <summary>
    /// Build/teardown context for spawners and modules — no static lookups. The frame, the sector's
    /// obstacle field, the hero and the dealt sector are injected at runtime from the host through the
    /// session (the field and hero null for headless/RL), the dependencies that cannot be dragged as
    /// serialized references.
    /// </summary>
    public readonly struct SectorBuildContext
    {
        public readonly IUnitService Units;
        public readonly IObjectiveService Objectives;
        /// <summary>This session's presentation policy — spawn seams apply it to what they instantiate.</summary>
        public readonly bool PresentationEnabled;
        public readonly Sector Sector;
        public readonly SessionFrame Frame;
        /// <summary>The field AI ships spawned into this sector sense; null for a sector without rocks.</summary>
        public readonly IObstacleField Field;
        public readonly Ship Hero;
        public readonly SectorEventBus Bus;
        /// <summary>The dealt sector this sector loaded as, whose values its parts read at setup; its position counts from 0.</summary>
        public readonly DealtSector Dealt;

        public SectorBuildContext(IUnitService units, IObjectiveService objectives, bool presentationEnabled,
            Sector sector, SessionFrame frame, IObstacleField field = null,
            Ship hero = null, SectorEventBus bus = null, DealtSector dealt = null)
        {
            Units = units;
            Objectives = objectives;
            PresentationEnabled = presentationEnabled;
            Sector = sector;
            Frame = frame;
            Field = field;
            Hero = hero;
            Bus = bus;
            Dealt = dealt;
        }
    }
}
