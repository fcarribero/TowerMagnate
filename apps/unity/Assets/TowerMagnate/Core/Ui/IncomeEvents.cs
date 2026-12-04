using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// Which money changes float over a unit (client-events.ts and incomeEvents.ts): a unit's money
    /// event with a unit id and an amount that is not zero.
    /// </summary>
    public static class IncomeEvents
    {
        public static bool TryFloat(EngineEvent e, out double amount, out string unitId)
        {
            amount = 0;
            unitId = "";
            if (!(e is UnitMoneyEvent money) || money.Amount == 0 || string.IsNullOrEmpty(money.UnitId)) return false;
            amount = money.Amount;
            unitId = money.UnitId;
            return true;
        }
    }
}
