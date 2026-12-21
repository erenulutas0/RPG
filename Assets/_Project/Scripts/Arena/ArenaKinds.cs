namespace Cryptforge.Arena
{
    // The two arenas of docs/55 section 9, answer 5. Ranked: the build's identity is kept (hero, weapon, skills, the types
    // of its efsun lines) and everything that is owned or rolled - the + level, the number of lines, each line's value - is
    // the same for both sides. Open: the gear counts in full, as the profile holds it.
    public enum ArenaMode
    {
        Ranked = 0,
        Open = 1
    }

    // The autopilot's habit, part of the build (docs/55 section 3.2, Raid's AI settings). Careful waits for each skill's
    // moment (a guard under 70 %, the Vent at four stacks); bold uses each skill whenever it can land.
    public enum ArenaPolicy
    {
        Careful = 0,
        Bold = 1
    }

    // How a weapon's strike lands (the run's WeaponBehavior and AttackPattern). One on one, a cleave or a blast has no
    // second target: the pattern is drawn by the view, and only the Daggers' rhythm (every third strike a crit) changes
    // the numbers.
    public enum ArenaWeaponPattern
    {
        DirectHit = 0,
        Cleave = 1,
        Area = 2,
        // The Cinder Saw (docs/74 section 3): a ring round the wielder; in the lane, the foe within its reach. No rhythm.
        Aura = 3,
        // docs/74 section 11 (task 37): the Gravity Anvil - its blow pins: the foe it lands on is dazed
        // DuelRules.PinDazeTicks (no walk, no swing, no skill; its clocks run on), as Groundbreak's daze, and is then immune
        // to the pin for PinImmuneTicks (task 41). A blow turned away does not pin.
        Pin = 4,
        // Ember Mines: a ready weapon with the foe within its reach lays a mine at the foe's place (task 41); armed after
        // DuelRules.MineArmTicks it bursts when the foe stands within MineTriggerMilli (the weapon's damage, never
        // critical); MineLifeTicks at most, MineCap at once (a new one takes the oldest's place).
        Mines = 5
    }

    // What sets an armed mine off (docs/74 section 13): the foe near it (every table), or, as research only, a foe near it
    // that is walking, or one that walks onto it - it stood off the armed mine and came back.
    public enum MineBurst
    {
        Near = 0,
        Walking = 1,
        SteppedOnto = 2
    }

    // A hero's passive in the lane beyond Ember Memory (ArenaHero.BurnOnHit), docs/74. None for the Vanguard and Ilya.
    public enum ArenaPassive
    {
        None = 0,
        // Nix's Quicksilver Stride, with the Bleed every Daggers crit opens (docs/74 section 2).
        Stride = 1,
        // Orr's Retort: what armour prevents is banked; at the threshold the Saw's next strike flares (section 3).
        Retort = 2,
        // Tess's Conductive, its duel stand-in: an arc on the foe after each shell (sections 4 and 6).
        Conductive = 3,
        // Sable's Beacon: the kindle's stacks on the same foe (section 5).
        Kindle = 4
    }

    // The six skills of docs/57 as the duel plays them.
    public enum ArenaSkillKind
    {
        // Forge Burst: Power (scaled) to the foe within Radius of the caster.
        Burst = 0,
        // Iron Resolve: damage taken -Power per mille for DurationTicks.
        Guard = 1,
        // Shield Rush: closes up to Radius on the foe at once (stopping at the weapon's reach), strikes Power (scaled) and
        // dazes the foe StunTicks.
        Rush = 2,
        // Crucible Vent: spends the foe's burn stacks, Power (scaled) each, when the foe is within Radius.
        Vent = 3,
        // Flame Sigil: a glyph of Radius round the caster's feet for DurationTicks; a foe standing in it walks SlowPermille
        // slower, catches a burn stack every BurnTickTicks of the glyph's life, and its burn deals Power per mille more.
        Sigil = 4,
        // Cinder Ward: absorbs Power per mille of the hero's own maximum health (never the arena's stretched one) for
        // DurationTicks; every blow it absorbs gives the striker Stacks burn stacks.
        Ward = 5,
        // docs/74's kinds, for the six-hero table only (ArenaRules.SixHeroes).
        // Phase Dash: Radius toward the foe over DurationTicks; a guard turning every blow away for StunTicks from the
        // first step. Used when the foe stands beyond the weapon's reach + 1 u.
        Dash = 6,
        // Quicksilver Flurry: every weapon strike primed (a crit x2) for DurationTicks.
        Flurry = 7,
        // Mirror Riposte: every blow turned away for DurationTicks; each turned opens a wound of Power per mille of it on
        // its striker.
        Riposte = 8,
        // Molten Guard: the hero's plate reads Power (armour, the game's points) more for DurationTicks.
        ArmourGuard = 9,
        // Groundbreak: Power (scaled) plus the Retort bank x the hero's flare on the foe within Radius, the bank emptied;
        // a daze of StunTicks.
        Groundbreak = 10,
        // Halo Cast, Piercing Volley: Power (scaled) on the foe within Radius (the line's length).
        Line = 11,
        // Overclock: the weapon's clock at Power per mille for DurationTicks (and one more arc).
        Overclock = 12,
        // Barrage: Stacks blows of Power (scaled) on the foe within Radius.
        Barrage = 13,
        // Coil Anchor: a zone of Radius at the caster's feet for DurationTicks; every BurnTickTicks from the press a foe
        // inside is slowed SlowPermille and takes Power (scaled at the press).
        Zone = 14,
        // Signal Flare: Power (scaled) on the foe within Radius and a mark for DurationTicks: the caster's strikes and
        // kindles on it deal Stacks per mille.
        Flare = 15,
        // Scatter Shot: Power (scaled) on the foe within Radius and a slow of SlowPermille for DurationTicks.
        Scatter = 16
    }

    // The gear's stats in GearStat's order (docs/54 section 6.1), their ids GearStatIds' - the arena reads the profile's
    // lines by id, never by the game's enum, so it needs no reference to the game's assembly (ArenaTablesTests pins the
    // ids and the values against the game's). Which ones the arena reads: ArenaRules.ArenaReads.
    public enum ArenaStat
    {
        Damage = 0,
        AttackSpeed = 1,
        CritChance = 2,
        MaxHealth = 3,
        Armour = 4,
        EliteDamage = 5,
        BurnDamage = 6,
        Area = 7,
        MoveSpeed = 8,
        PickupRadius = 9,
        AbilityCooldown = 10,
        Healing = 11,
        Luck = 12
    }

    // What the "why" summary credits (DuelCredits): the source of a health swing in a fighter's favour - damage it dealt or
    // damage it kept off itself. Append, never reorder: telemetry writes the ids.
    public enum ArenaEffect
    {
        // The weapon's strikes, less the shares the bonuses below take of them.
        Weapon = 0,
        // The extra of critical strikes: the base 10 % chance and the Daggers' every-third rhythm.
        Crits = 1,
        ForgeBurst = 2,
        IronResolve = 3,
        ShieldRush = 4,
        CrucibleVent = 5,
        // The Sigil's heat (its burn's extra inside the glyph); the stacks it adds burn as Ember Memory's.
        FlameSigil = 6,
        // What the ward absorbed.
        CinderWard = 7,
        // Ember Memory's burn, Ilya's passive.
        EmberBurn = 8,
        // The build's bonuses - ranked: its efsun line types; open: its whole gear (main stats and lines).
        Damage = 9,
        AttackSpeed = 10,
        Crit = 11,
        Health = 12,
        Armour = 13,
        BurnDamage = 14,
        MoveSpeed = 15,
        AbilityCooldown = 16,
        // The round's dealt boon (docs/57 section 7: variety is dealt, not pressed).
        Boon = 17,
        // docs/74's, the six-hero table's only. A passive's or a skill's blows, or what it kept off.
        Bleed = 18,
        PhaseDash = 19,
        QuicksilverFlurry = 20,
        MirrorRiposte = 21,
        Retort = 22,
        MoltenGuard = 23,
        Groundbreak = 24,
        HaloCast = 25,
        Conductive = 26,
        Overclock = 27,
        Barrage = 28,
        CoilAnchor = 29,
        Kindle = 30,
        SignalFlare = 31,
        PiercingVolley = 32,
        ScatterShot = 33,
        // docs/74 section 11 (task 37), the shared weapons' table only: the Anvil's pin (a Daze's effect) and a mine's burst.
        Pin = 34,
        Mines = 35
    }
}
