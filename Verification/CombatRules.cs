using System;

/// <summary>Headless checks against the same decision rules used in the Unity runtime.</summary>
internal static class CombatRules
{
    private static int count;
    static void Check(string label, bool ok)
    {
        if (!ok) throw new Exception(label);
        count++;
    }

    public static void Main()
    {
        const float none = float.PositiveInfinity;
        var bash = new CastRule(CastNeed.Enemy, 7, CastEffect.Damage, .8f, moves: true);
        Check("outside bash reach", !bash.Allows(10, 1, none, false));
        Check("back turned", !bash.Allows(4, -.1f, none, false));
        Check("rooted", !bash.Allows(4, 1, none, true));
        Check("bash in reach", bash.Allows(4, .9f, none, false));
        var hymn = new CastRule(CastNeed.Wounded, 8, CastEffect.Healing);
        Check("heal denied at full health", !hymn.Allows(2, 1, none, false));
        Check("wounded friend out of reach", !hymn.Allows(2, 1, 9, false));
        Check("wounded self", hymn.Allows(none, 0, 0, true));
        Check("wounded nearby ally", hymn.Allows(none, 0, 4, false));
        var open = new CastRule(CastNeed.Free, 0, CastEffect.Block);
        Check("reactive shield without a visible target", open.Allows(none, 0, none, false));
        var receipt = new CastReceipt(14);
        Check("old trap rejected", !receipt.Accept(13, CastEffect.Control, CastEffect.Control));
        Check("unrelated hit rejected", !receipt.Accept(14, CastEffect.Control, CastEffect.Damage));
        Check("correct trap", receipt.Accept(14, CastEffect.Control, CastEffect.Control));
        Check("multiple colliders only pay once", !receipt.Accept(14, CastEffect.Control, CastEffect.Control));
        receipt = new CastReceipt(15);
        Check("new cast independent", receipt.Accept(15, CastEffect.Control | CastEffect.Damage, CastEffect.Damage));
        Check("tick cannot claim again", !receipt.Accept(15, CastEffect.Control | CastEffect.Damage, CastEffect.Control));
        Check("maintain target", !SquadCombatRules.MaySwitch(.1f,.55f,.8f,.7f,false,true,true));
        Check("finish vulnerable enemy", SquadCombatRules.MaySwitch(.1f,.55f,.8f,.2f,false,true,true));
        Check("protect an existing finish", !SquadCombatRules.MaySwitch(.4f,.55f,.2f,.15f,true,true,true));
        Check("ally focus exception", SquadCombatRules.MaySwitch(.3f,.55f,.8f,.5f,true,true,true));
        Check("new target beyond reach", !SquadCombatRules.MaySwitch(.3f,.55f,.8f,.1f,true,true,false));
        Check("switch from a distant enemy", SquadCombatRules.MaySwitch(.1f,.55f,.6f,.6f,false,false,true));
        Check("timeout releases lock", SquadCombatRules.MaySwitch(.56f,.55f,.2f,.8f,false,true,true));
        Check("close melee tap", SquadCombatRules.TridentDraw(2,3,25,.65f,1.45f) == 0f);
        Check("ranged throw", SquadCombatRules.TridentDraw(10,3,25,.65f,1.45f) > .65f);
        Check("longer draw at distance", SquadCombatRules.DrawFraction(20,30) > SquadCombatRules.DrawFraction(3,30));
        Check("bounded draw", SquadCombatRules.DrawFraction(40,30) <= .81f);
        Check("no lead for ray", SquadCombatRules.ProjectileTime(20,0) == 0f);
        Check("muzzle offset", Math.Abs(SquadCombatRules.ProjectileTime(21,40) - .5f) < .0001f);
        Check("cover preferred", SquadCombatRules.RetreatScore(10,7,true,0,false) >
                                 SquadCombatRules.RetreatScore(12,7,false,0,false));
        Check("regroup preferred", SquadCombatRules.RetreatScore(10,7,true,2,true) >
                                  SquadCombatRules.RetreatScore(10,7,true,8,true));
        Console.WriteLine($"Passed {count} squad combat checks.");
    }
}
