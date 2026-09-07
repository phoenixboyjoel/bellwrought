// Bellwrought.Bosses.Morrowfang — every id, cue and asset path Morrowfang owns, in one place (spec §16).
// Ids obey the project grammar (SHARED_CONTRACTS §4 / IdRules): boss attack ids are `morrowfang.pN.snake_case`.
// Nothing here allocates; the constants are compile-time strings so the data generator, the runtime and the
// EditMode tests all name the same things and a rename cannot half-land.
namespace Bellwrought.Bosses.Morrowfang
{
    public static class MorrowfangIds
    {
        public const string BossId = "morrowfang";
        public const string DisplayName = "Morrowfang, Hound of the First Toll";

        // ---- Phase One branches (spec §16.5)
        public const string BellJawSnap = "morrowfang.p1.bell_jaw_snap";
        public const string ForeclawRake = "morrowfang.p1.foreclaw_rake";
        public const string RakeBiteDelay = "morrowfang.p1.rake_bite_delay";
        public const string ChainPounce = "morrowfang.p1.chain_pounce";
        public const string DraggingCircle = "morrowfang.p1.dragging_circle";
        public const string CollarToll = "morrowfang.p1.collar_toll";
        public const string ShoulderRush = "morrowfang.p1.shoulder_rush";

        // ---- Phase Two branches (spec §16.7)
        public const string TwinPounce = "morrowfang.p2.twin_pounce";
        public const string BrokenToll = "morrowfang.p2.broken_toll";
        public const string ChainReversal = "morrowfang.p2.chain_reversal";
        public const string FirstTollFrenzy = "morrowfang.p2.first_toll_frenzy";

        // ---- Step attack ids that are not the branch id (multi-step branches; each resolves to one AttackDefinition)
        public const string RakeBiteDelayRake = "morrowfang.p1.rake_bite_delay_rake";
        public const string RakeBiteDelayBite = "morrowfang.p1.rake_bite_delay_bite";
        public const string CollarTollRingOne = "morrowfang.p1.collar_toll_ring_one";
        public const string CollarTollRingTwo = "morrowfang.p1.collar_toll_ring_two";
        public const string TwinPounceFirst = "morrowfang.p2.twin_pounce_first";
        public const string TwinPounceSecond = "morrowfang.p2.twin_pounce_second";
        public const string BrokenTollRingOne = "morrowfang.p2.broken_toll_ring_one";
        public const string BrokenTollShards = "morrowfang.p2.broken_toll_shards";
        public const string BrokenTollRingTwo = "morrowfang.p2.broken_toll_ring_two";
        public const string ChainReversalArc = "morrowfang.p2.chain_reversal_arc";
        public const string ChainReversalReturn = "morrowfang.p2.chain_reversal_return";
        public const string FrenzyRake = "morrowfang.p2.frenzy_rake";
        public const string FrenzyRakeOpposite = "morrowfang.p2.frenzy_rake_opposite";
        public const string FrenzyBite = "morrowfang.p2.frenzy_bite";
        public const string FrenzyRush = "morrowfang.p2.frenzy_rush";

        // ---- Anti-repeat groups (spec §15.3 "Anti-repeat group")
        public const string GroupSnap = "snap";
        public const string GroupRake = "rake";
        public const string GroupPounce = "pounce";
        public const string GroupCircle = "circle";
        public const string GroupToll = "toll";
        public const string GroupRush = "rush";
        public const string GroupFrenzy = "frenzy";

        // ---- Cues. Undeflectable melee reuses the project-wide floor cue (SHARED_CONTRACTS §8; A4 §9);
        //      everything bespoke to Morrowfang is old brass and sickly amber (spec §11.6) and is paired with
        //      a sound and a shape, never colour alone (spec §11.6 "must not rely on color alone").
        public const string CueCollarClickOne = "morrowfang.cue.collar_click_one";
        public const string CueCollarClickTwo = "morrowfang.cue.collar_click_two";
        public const string CueShoulderRise = "morrowfang.cue.shoulder_rise";
        public const string CueChestLow = "morrowfang.cue.chest_low";
        public const string CueChainTaut = "morrowfang.cue.chain_taut";
        public const string CueChainDrag = "morrowfang.cue.chain_drag";
        public const string CueChainSnag = "morrowfang.cue.chain_snag";
        public const string CuePawScrape = "morrowfang.cue.paw_scrape";
        public const string CueTwoBell = "morrowfang.cue.two_bell";
        public const string CueFrenzy = "morrowfang.cue.first_toll_frenzy";
        public const string CueCollarBreak = "morrowfang.cue.collar_break";

        // ---- Arena anchors (spec §16.3 / §11.7). Visual north holds the silent bell arch.
        public const string AnchorCentre = "centre";
        public const string AnchorEntranceSouth = "entrance.south";
        public const string AnchorBellArchNorth = "arch.north";
        public const string AnchorBossIntro = "boss.intro";
        public const string AnchorBossPractice = "boss.practice";
        public const string AnchorPlayerPractice = "player.practice";
        public const string AnchorDeathStaging = "death.staging";

        // ---- Asset paths (generated; D-017)
        public const string DataFolder = "Assets/Bellwrought/Data/Bosses/Morrowfang";
        public const string BranchFolder = DataFolder + "/Branches";
        public const string AttackFolder = DataFolder + "/Attacks";
        public const string BossAssetPath = DataFolder + "/Morrowfang.asset";
        public const string PhaseOneAssetPath = DataFolder + "/MorrowfangPhaseOne.asset";
        public const string PhaseTwoAssetPath = DataFolder + "/MorrowfangPhaseTwo.asset";
        public const string PrefabFolder = "Assets/Bellwrought/Prefabs/Bosses/Morrowfang";
        public const string PrefabPath = PrefabFolder + "/Morrowfang.prefab";
        public const string MaterialFolder = PrefabFolder + "/Materials";
        public const string ArenaMaterialFolder = "Assets/Bellwrought/Art/Arenas/Morrowfang";
        public const string ScenePath = "Assets/Bellwrought/Scenes/Bosses/Morrowfang.unity";

        /// <summary>Stable combatant id for the encounter (player = 1, Practice Effigy = 2, Morrowfang = 3).</summary>
        public const int CombatantId = 3;
    }
}
