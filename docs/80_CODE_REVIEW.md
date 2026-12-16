# 80 - A review of the game's code (2026-12-15)

docs/73 task 34. The lead reviewed the server; this reviews the game, five parts, one section and one PR a part. It
looks for bugs a player would meet, not for style. Each finding has:
- the file and line;
- what the player would see;
- how sure it is;
- how it was checked.

Each finding was put to a refutation first (a guard elsewhere, a path that cannot happen), and what could not be supported
is left out. Fixes go only in files that `Tools/CombatChecks` compiles, each with a test that failed first
(`Tools/CombatChecks/CodeReviewTests.cs`).

## (a) Save, Economy, Progression, Monetisation

**Read fully:**
- **Save:** ProfileSaveData, ProfileMigration, ProfileStore, ProfileGearSave, ProfileSkillsSave, ProfileTiersSave,
  UnsavedProfile, ArenaSaveStore, ProfileLoadStatus, ProfileLocation.
- **Economy:** RunBank, RunLoot, RewardService, GroundDrops.
- **Progression:** Anvil, AnvilRule, AnvilTable, EfsunRule, GearCurrency, HeroStats, ModifiableStat, StatModifier,
  UpgradeStat, HeroStatsBinding, UpgradeService, ForgeService, RelicShop, HeroSkillUnlock, MapUnlock, CheckpointService,
  DescentStart, LootRule, DifficultyTier, GearStats, GearLoadout, ItemInstance, ItemDrop, OfferWeights, UpgradeOption,
  WeaponRoster, WeaponOption, RunChoices.
- **Monetisation:** RewardLedger, RewardLedgerStore, SmallSaveFile, RewardOfferRule, AdCounters,
  RewardOfferCoordinator, EntitlementService, EntitlementCache, IStoreEntitlements, FlatJson, MonetisationRuntime.
- **Cross-checked where the paths led:** Core/RunState, parts of PlayerProfile, ProfileGear.Restore, ProfileTiers,
  ProfileSkills.Restore, excerpts of CombatSetup and of RunResultView.Offer, EncounterController's death guards.

**Skimmed:** RunRandom (its streams and NextBelow), UpgradeRarity.

**Not read:**
- **Economy:** LootText.
- **Progression:** EvolutionRule, RelicRuntime, RelicOption, SharedWeaponPool, ProgressionLever, WeaponCard, GearText,
  GearStat, ItemTemplate, UpgradeOffer, ForgeOption, CheckpointOption, the small enums and records.
- **Monetisation:** the fakes and interfaces (IAdConsent, IRewardedVideo, FakeAdConsent, FakeRewardedVideo,
  FakeStoreEntitlements), MonetisationTelemetry, PlaySessionForwarder.

**The headline:** nothing found loses or doubles gold or items, credits a reward twice, or crashes on an old save, along
every path traced end to end. Four findings survived, all of low severity.

| # | Where | What the player sees | How sure | Done |
|---|---|---|---|---|
| 1 | Monetisation/EntitlementCache.cs: Load, Read, Save | After an older APK is installed over a newer one, a "skip reward videos" owner loses the skip until the store answers. Offline that can be the whole session. The newer build's cache file is moved to `.bak` by the first save and deleted by the second. `RewardLedgerStore`, `ArenaSaveStore` and `ProfileStore` all treat a newer file as read-only; this store did not. | Certain (the path traced Load → Read → Refresh → Persist → Write). The impact waits for the real store and a downgrade. | **Fixed.** As the reward ledger does: a newer build's copy makes the cache read-only for the session, and nothing is written. Test: `ANewerBuildsEntitlementCacheIsKeptWhole` (it failed: the file was moved). |
| 2 | Save/ProfileSaveData.cs:8-10, 66-91; ProfileStore.cs:327-388 | After a downgrade and an upgrade back, the skill 2/3 toast shows again, and the placed chain's record (a development switch) returns to 0. An older build of the same `saveVersion` 6 drops the fields added within 6, and its next save writes the file without them. | Certain. The comment says keeping version 6 was deliberate. | **Not changed.** A known trade-off with cosmetic or development-only impact. The fix would be a version bump for each added field, which is the lead's call. |
| 3 | Monetisation/RewardOfferCoordinator.cs:393-404 (`CreditAndResolve`) | Storage full: the ledger records the bonus as credited, but the gold deposit's profile save fails. The gold lives only in `UnsavedProfile`, in memory, so a kill before a later save loses it, and the offer is not shown again that run. The player is told the save failed (`ProfileNoticeView.TellSaveFailed`). | Possible. The header ("loses the bonus, never doubles it") accepts this for a crash; a full disk is a second way in. | **Not changed.** Losing the bonus rather than doubling it is the design's own choice. Task 33's full-disk cases cover the store. |
| 4 | Core/ProfileGear.cs:297-299, fed by Save/ProfileGearSave.cs:51-52; Progression/Anvil.cs:228-229 | With a damaged or hand-edited file whose pending reroll lines are all invalid, "keep new" wipes the piece's lines. The restore checked the raw array's length, not the repaired lines. | Possible, and only with a damaged file; a normal save always writes valid lines. | **Fixed.** A pending reroll stands only when it comes back whole (as many good lines as the piece holds); otherwise it is dropped and the piece keeps its own. Test: `ADamagedPendingRerollNeverWipesAPiecesLines` (it failed: a pending reroll with no lines stood). |

**Checked and ruled out**, so the next reviewer does not repeat them:
- **Gold.** The gate's and the run end's deposits do not overlap: `DepositUpTo` deposits only the difference, and an ended
  run takes no more gold.
- **Loot.** Materials and boosters are counted per kind, and `Settle` is idempotent. A boss's or an elite's loot cannot be
  paid twice: each death is reported once.
- **The Anvil.** It checks the cost, then spends, changes and saves in one step, and refuses to melt an equipped item.
- **The save.** The tmp/bak rotation, the revision order after recovery, and the migrations 1→6 (each sets its new
  fields) hold.
- **The reward offer.** A credit is once per run id, and run ids are unique across launches.
- **The purchase.** A query answered while a purchase is open, and a pending purchase, are both handled.
- **Upgrade cards.** The offer is closed before its effects are applied, and the stack caps hold.
- **The thresholds.** No off-by-one in the XP formula or the Anvil's tables.
