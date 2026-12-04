using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// What the placement check reads of one frame: the layout, the cash, the stars, whether a bomb
    /// threat is active, the lobby heights and the elevator cars. Holds references only, so making
    /// one from a frame allocates nothing.
    /// </summary>
    public readonly struct PlacementInput
    {
        public readonly LayoutSnapshot Layout;
        public readonly double Money;
        public readonly int Stars;
        /// <summary>A bomb event of any phase is active, chosen or not (UnitLimits.BombLockError).</summary>
        public readonly bool BombActive;
        /// <summary>By dense level index: the main lobby's height on level 1, a sky lobby's on its level, 0 elsewhere.</summary>
        public readonly IReadOnlyList<int> LobbyHeights;
        /// <summary>The drawn cars, the first CarCount entries, for a resize that would strand riders.</summary>
        public readonly CarRecord[] Cars;
        public readonly int CarCount;

        public PlacementInput(LayoutSnapshot layout, double money, int stars, bool bombActive, IReadOnlyList<int> lobbyHeights, CarRecord[]? cars = null, int carCount = 0)
        {
            Layout = layout ?? throw new ArgumentNullException(nameof(layout));
            Money = money;
            Stars = stars;
            BombActive = bombActive;
            LobbyHeights = lobbyHeights ?? throw new ArgumentNullException(nameof(lobbyHeights));
            Cars = cars ?? Array.Empty<CarRecord>();
            CarCount = cars == null ? 0 : Math.Min(carCount, cars.Length);
        }

        /// <summary>The input of a taken frame. The frame must hold a layout (a tower is loaded).</summary>
        public static PlacementInput From(RenderFrame frame)
        {
            if (frame == null) throw new ArgumentNullException(nameof(frame));
            var layout = frame.Layout ?? throw new InvalidOperationException("The frame has no layout");
            var status = frame.Ui.Status;
            return new PlacementInput(layout, frame.Money, status.Stars, status.BombActive, layout.LobbyHeights, frame.Cars, frame.CarCount);
        }
    }
}
