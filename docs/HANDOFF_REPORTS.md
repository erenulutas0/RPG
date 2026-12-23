# Handoff reports

Append-only log between Claude sessions working on Cryptforge (see `docs/HANDOFF_2026-12-08.md` section 9). Newest entry at
the bottom. Each entry: a Turkish summary line for the owner, then English details.

---

## 2026-12-08 - previous lead (Claude Opus 5.5), handing over

**Özet:** Geliştirme yeni bir Claude oturumuna devrediliyor. Son durum main `43a3c756`'da; ayrıntılar handoff dosyasında.

- Last pushed commit before this report: `43a3c756` (lead-integrate-42 == main == origin/main).
- Latest APK `Builds/Android/Cryptforge-Prototype-682e70fd.apk` (A6734014..., 76,803,207 bytes) is built but not
  installed; the S23 runs be98f7a4's APK with `nix.txt` on.
- No agents or Unity runs in flight; worktrees removed.
- Open owner questions: handoff section 6. Suggested next work: section 7.

---

## 2026-12-08 - new lead (Claude Opus 5.5), taking over

**Özet:** Devraldım. Depo handoff'ta yazıldığı gibi; küçük farklar aşağıda. Önce senin cevaplarını (bölüm 6) alıp telefon
testiyle başlamayı öneriyorum.

- Started from `ae54f642` (the handoff commit on top of `43a3c756`); `lead-integrate-42` == `main` == `origin/main`.
- State as I read it: three shipped floors + the Final Swarm on the court map, the Vanguard and Ilya, the weapon roster
  as default. Everything newer (Nix, the three new heroes, the shared weapons, progression + the gate magnet, the Choir
  and Observatory greyboxes, the shelved open map) sits behind development switches, byte-identical without them.
  Latest APK `Builds/Android/Cryptforge-Prototype-682e70fd.apk` checked: 76,803,207 bytes, SHA-256 `a6734014cf970cda...`,
  not installed. No Unity lockfile, no extra worktrees, no agents in flight.
- Differences from the handoff: (1) main is `ae54f642`, not `43a3c756` (the handoff commit itself - expected).
  (2) The tree is not clean "except ArtDirection": also untracked `BOLUM_OKUMA_VE_KANON_KAYDI.md`,
  `EDITORYAL_ONCELIK_VE_YAYIN_HAZIRLIGI.md`, `TAM_ROMAN_DEGERLENDIRMESI.md` (2026-12-06, not game files),
  `vaults-research/` (probe logs) and `Tools/ArtReview/Run-SawRuntimeProof.ps1` + `SawRuntimeCapture.cs`
  (2026-11-25). I leave all of them untracked and untouched. (3) 60 local branches remain (`lead-integrate-*` and older
  agent branches); harmless, cleanup only with the owner's yes.
- Working rule from the owner (2026-12-08): the owner keeps this session at effort "high" and lets the lead pick each
  subagent's effort per task (e.g. low for searches/doc edits, medium for routine code, high/xhigh for balance,
  parity-sensitive rules and integration reviews).
- Plan for this session: (1) ask the owner the open questions of handoff section 6 in Turkish with recommendations;
  (2) then section 7 in order - phone test of 682e70fd with `progression.txt` + `bastion.txt` if the owner agrees,
  telemetry read, fixes; boss shares and progression reads after the owner's answers. No Assets/ changes yet.

---

## 2026-12-08 - new lead (Claude Opus 5.5), boss shares on seeds 1-2000

**Özet:** Telefon dolu olduğu için APK kurulmadı. Bunun yerine boss paylarını (açık soru 3) 2000 seed'de ölçtüm: önerilen
g3h ayarı hiçbir oyuncu tipine zarar vermiyor; tüm dikkatli dövüşler 45-65 sn bandında ama Nix üst, Sable alt kenarda.

- Owner (2026-12-08): do not install the APK for now (the phone is full); look at other work.
- Ran docs/70 section 7's g3h against today's shares on the exploration seeds 1-2000 (six heroes, four cohorts, human
  hands, binary from main `42c1aea6`; 2 x 24,000 runs, ~1.5 h; data in `E:/bossshares-71/`, outside the repository).
  No blocks spent, no code or default changed.
- Result (docs/70 section 14): careful +0.62, standing +3.40, first-card +1.01, clumsy +0.53 points, every bound above
  zero (the 200-seed clumsy -1.00 was noise). Careful fight P50s 45.1-65.1 s on all three bosses; Nix at the top edge,
  the Beaconkeeper at the bottom (about half their fights inside the band).
- Recommendation for the owner: adopt g3h when the six heroes ship, with a confirmation block (next fresh block 32001);
  narrowing the Nix/Beaconkeeper spread is a kit question (docs/69 5.7), not a share question.
- Commits: this docs-only commit (docs/70 section 14 + this entry). No Unity run, no APK, nothing on the phone.

---

## 2026-12-08 - new lead (Claude Opus 5.5), Nix and the Beaconkeeper's boss spread

**Özet:** Nix'in boss dövüşlerinin uzun olmasının sebebi hasar değil menzil: simülasyondaki oyuncu bossu 1.8'lik Hançer
menzilinin dışından kaçırıyor. Nix'in Hançer menzilini 2.2 yapmak dövüşleri 52-59 sn'ye indiriyor, Nix'i Vanguard'dan biraz
zor bırakıyor. Sable olduğu gibi kalsın. Henüz oyuna uygulanmadı.

- Owner (2026-12-08): "Evet, ona bak" - look at narrowing the Nix/Beaconkeeper gate-fight spread.
- Probes (seeds 1-400, under g3h): Nix's wound on bosses, the Daggers' boss damage and closing in barely move it (-1 to
  -4 s); the Daggers' reach does (2.5: -10 to -13 s). The Beacon off the bosses costs the weak cohorts 2-4 points.
- Read on seeds 1-2000: Nix reach 2.2: careful +9.8, standing +8.2, first-card +22.2, clumsy +12.6 points, fights
  52-59 s. Proposal in docs/70 section 15: reach 2.2 in Nix's kit alone (the Daggers stay 1.8 for the shared pool).
- Code: `Tools/CombatChecks/NewHeroesResearch.cs` gains three research words (explicit test only; no simulation or
  Assets change, Unity compiles none of it). CombatChecks 1,553 passed. Pushed on that basis without the Unity gate.
- Caveat for the owner: the gap is the pilot's footwork; the owner's one Nix phone run (12-06) felled the Warden in 33.6 s.
- Open: the owner's yes to build Nix's reach (scene + simulation, then a confirmation block when the six ship).

---

## 2026-12-09 01:40 - new lead (Claude Opus 5.5), Nix's reach built; the Bastion's and Sable's skills 2-3

**Özet:** Nix'in Hançer menzili 2.2 oyuna eklendi (sadece nix.txt ile). Bastion ve Sable'ın 2-3. yetenekleri bir ajan
tarafından oyuna ve simülasyona eklendi (skills.txt ile). Tam Unity testi geçti, APK derlendi (telefona kurulmadı), GitHub'a
gönderildi. Sahip uyurken gece boyu çalışma sürüyor.

- Owner (2026-12-08 evening): "Evet, ekle" (build Nix's reach 2.2); multi-agent work allowed; resume on your own after
  the 5-hour cap; overnight (~15 h) keep working, keep the machine awake. Done with an hourly session cron and a
  keep-awake hold plus a background keepalive task.
- Built: `RiftbladeReachRule` (flat +0.4 on the Daggers Nix carries, scene + simulation one body). At 2.2 the Daggers
  are no short weapon for the pilot (`FootworkRule.ShortReach` 2.0): the dash hold at the Warden's feet no longer comes
  (docs/46 section 8). Built vs research lever: 400 of 400 runs identical.
- Agent `agent-skills-sable-bastion` merged (docs/69 section 12): Groundbreak, Halo Cast, Piercing Volley, Scatter Shot
  as skills 2-3 behind the hero files + `development/skills.txt`. Lead fixes: the new flow tests expect the skills log
  line; Nix's late-press test reads seeds 1-40 together (Mono vs .NET per-seed divergence).
- Tests: CombatChecks 1,563 green; the byte-identical gate 15 of 17 (Nix's reach; the agent's own gate for the skills);
  full Unity gate at `1e2af7b1`: EditMode 2116/2116, PlayMode 645 passed + the 6 known skips (the Keeper flow's earlier
  failure was load: it passed here). APK `Builds/Android/Cryptforge-Prototype-1e2af7b1.apk`, 76,814,063 bytes,
  SHA-256 995DBBB9..., not installed.
- Disk: C: hit 0 bytes free during the Unity run (Unity's temporary files; 6.3 GB free again after it). Nothing on C:
  was deleted. Agents set TMP/TEMP to E: for their runs.
- Running: agent `agent-tess-barrage` (Tess's skill 2 design, simulation only); agent `agent-nix-skills` finished
  (Quicksilver Flurry + Mirror Riposte built; to merge and Unity-test next).
- For the owner: the boss shares (docs/70 14) and Nix's place with all skills (agent's note: with skills 2-3 the clumsy
  Nix out-climbs the Vanguard's skill-1 run) want a read with every hero carrying skills 2-3.

---

## 2026-12-09 03:20 - new lead (Claude Opus 5.5), Nix's skills 2-3 and Tess's Barrage research

**Özet:** Nix'in 2-3. yetenekleri (Cıva Fırtınası, Ayna Karşılığı) oyuna eklendi; Tess için Barrage yeteneği simülasyonda
tasarlanıp ölçüldü (beceriksiz oyuncuya +7/+9 puan). Tam Unity testi geçti, APK derlendi (kurulmadı), gönderildi. Tess'in
yeteneklerini oyuna ekleyen ajan çalışıyor.

- Merged `agent-nix-skills` (docs/46 section 9): Quicksilver Flurry 3 s / 20 s, Mirror Riposte 1.2 s / 18 s, built on the
  skills 2-3 path (scene + simulation, one body; behind nix.txt + skills.txt). The agent re-read them at reach 2.2: they
  still look right; with both skills the clumsy Nix out-climbs the Vanguard's skill-1 run - a read with every hero
  carrying skills 2-3 is due before any of this ships.
- Merged `agent-tess-barrage` (docs/69 section 13): Barrage (three Mortar shells on the densest point, 12 s) as skill 2
  and Coil Anchor as skill 3, a research lever; seeds 1-2000, human hands: clumsy +7.15 (today's roster) / +9.05 (six),
  careful fights within a second, the other cohorts 0 to +1.35. Recommended for the scene; an agent is building it.
- Lead fixes: the new flow tests expect the skills switch's log line (10 PlayMode failures in total, all that).
- Checks: CombatChecks 1,577; the byte-identical gate main 71291d47 vs df323d8f 15 of 17; full Unity gate at df323d8f
  EditMode 2130/2130, PlayMode 649 + the 6 known skips. APK `Builds/Android/Cryptforge-Prototype-df323d8f.apk`,
  76,816,299 bytes, SHA-256 AFB264DE..., not installed.

---

## 2026-12-09 05:20 - new lead (Claude Opus 5.5), the new floors' bosses proposed

**Özet:** Yeni iki katın bossları için tasarım önerisi yazıldı (docs/71): Koro Şefi Dokuz çanı kendisi çalar, Aç Gökbilimci
dönen bir ışın ve %50'de küllü dalga. Hiçbir şey yapılmadı; sayılar başlangıç. Kararların sende (bölüm 8). 5 saatlik sınır
gece bir kez doldu, sıfırlanınca iş kaldığı yerden sürdü.

- docs/71_NEW_FLOOR_BOSSES.md (a design agent's proposal, reviewed by the lead): Choirmaster Nine conducts the Choir's
  bell (nine-beat count, downbeat rings, the toll with pillar shadows as shelter, a hushed pillar in phase two); the
  Starved Astronomer turns a lens beam like a clock hand, a sun spot on the Warden's clock, and at 50 % calls the ash
  tide over the middle terrace. Starting shares, rows to measure, build steps (~21 agent-days), placement as floors 4-5
  with the Final Swarm after. Seven owner questions in its section 8.
- The 5-hour cap stopped the Tess scene-build agent at 05:10 mid-read; resumed after the reset.

---

## 2026-12-09 06:50 - new lead (Claude Opus 5.5), Tess's skills 2-3 built

**Özet:** Tess'in 2-3. yetenekleri (Yaylım Ateşi / Barrage, Bobin Çapası / Coil Anchor) oyuna eklendi. Artık altı
kahramanın hepsinin 2-3. yeteneği var (geliştirme ayarlarıyla). Tam Unity testi geçti, APK derlendi (kurulmadı), gönderildi.

- Merged `agent-tess-skills` (docs/69 section 14): AbilityKind Barrage 15, CoilAnchor 16; the research kit skills moved
  onto the skills 2-3 path; seeds 1-2000 built vs research within 0.4 points (clumsy +7.20 today / +8.60 six).
- `NewHeroesResearch`'s s2 / s3 now work for every hero (the Vanguard's and Ilya's docs/57 skills), for a roster read
  with every hero carrying skills 2-3 (running, seeds 1-1000, g3h's shares).
- Checks: CombatChecks 1,586; Unity filters (EditMode 146, PlayMode 95) green with no fixes; the agent's byte-identical
  gate 15 of 17; full Unity gate at 4dfffea5 EditMode 2139/2139, PlayMode 653 + the 6 known skips. APK
  `Builds/Android/Cryptforge-Prototype-4dfffea5.apk`, 76,823,971 bytes, SHA-256 552B9BEF..., not installed.
- Running: agent `agent-b0-placement` (docs/71's B0: floors 4-5 placed in the simulation, default off).

---

## 2026-12-09 07:15 - new lead (Claude Opus 5.5), the roster with every hero's skills 2-3

**Özet:** Altı kahraman 2-3. yetenekleriyle ölçüldü (docs/70 bölüm 16). Nix yine Vanguard'dan biraz zor; en çok Sable
güçleniyor (ayakta duran oyuncu +28 puan), ama Sable'ın boss dövüşleri 43-44 sn'ye düşüyor (bandın altı). Bastion'un ek
yardıma ihtiyacı yok.

- Read: six heroes x (skill 1 alone ; skills 1-3), g3h's shares, four cohorts, human hands, seeds 1-1000 (~1.5 h).
- Proposal: if the six ship with skills, look first at the share of the Beaconkeeper's skills on a gate boss; nothing
  changed yet.

---

## 2026-12-09 09:45 - new lead (Claude Opus 5.5), B0: the new floors placed as floors 4-5 (simulation)

**Özet:** Koro ve Gözlemevi simülasyonda 4. ve 5. kat olarak yerleştirildi (varsayılan kapalı). Bulgu: bugünkü iki
kahramanla 5. kat bir duvar - dikkatli oyuncu tırmanışı %39 bitiriyor (bugün dört katta %96). Altı kahramanla duvar
kalkıyor. Zorluk ayarı (B0b) ölçülüyor. Gönderildi.

- Merged `agent-b0-placement` (docs/71 section 9): `FoundryLevers.NewFloorsPlaced`, the Warden stand-in at both gates
  (shares 3.6 / 2.4, careful fights 51-58 s), arrival levels 53 / 60 / finale 67, the finale raised x1.96 costs nothing
  (recommended). Floor 5: 42 % of careful runs that reach it clear it on the release roster (the horde kills; the hero
  arrives at its gate at 0.44 health); 77-99 % with the six heroes.
- Checks: CombatChecks 1,592; Unity filters 64/64; the byte-identical gate main vs 7c36f5c9 15 of 17; full Unity gate
  at 7c36f5c9 PlayMode 653 + the 6 known skips, EditMode green. APK `Builds/Android/Cryptforge-Prototype-7c36f5c9.apk`,
  76,823,147 bytes, SHA-256 18B9B2DF..., not installed.
- Running: agent `agent-b0b-tiers` (a tier lever for floors 4-5, docs/71 section 10).

---

## 2026-12-09 13:10 - new lead (Claude Opus 5.5), B0b: the new floors' tiers; overnight summary

**Özet:** 5. kattaki duvar çözüldü: 4-5. katların zorluğu 3. kattan sonra kat başına x1.05 artınca dikkatli oyuncu 5. katı
%96.8 geçiyor (önce %42). Gece boyunca: Nix menzili, altı kahramanın 2-3. yetenekleri, boss payları ve roster okumaları,
yeni katların boss tasarımı (docs/71) ve yerleşimi (B0, B0b). Hepsi geliştirme ayarlarının arkasında; yayın sürümü aynı.

- Merged `agent-b0b-tiers` (docs/71 section 10): `ClimbScaling.HealthAbove` / `DamageAbove` (one body), research levers
  for the new floors' tier growth, `NewFloorsTiered` = x1.05 a floor above floor 3, the stand-in at 4.6 / 3.6.
  Release roster, seeds 1-2000: floor 5 cleared by 96.8 / 92.7 / 93.9 / 96.3 % of arrivals (careful / standing /
  first-card / clumsy), the careful climb 93 % (today's four stages 96 %). The horde-clock cap does not help.
  Alternative if the floors ship with the six heroes: x1.2 at 4.2 / 3.0.
- Checks: CombatChecks 1,596; Unity filters 50/50; gate main vs e0a163a2 15 of 17; full Unity gate EditMode 2149/2149,
  PlayMode 653 + the 6 known skips. APK `Builds/Android/Cryptforge-Prototype-e0a163a2.apk`, 76,823,679 bytes,
  SHA-256 37B54C89..., not installed.
- The overnight pushes, in order: 71291d47 (Nix's reach 2.2; the Bastion's and Sable's skills 2-3), 3b2bd399 (Nix's
  skills 2-3; Tess's Barrage research), 5bf897a7 (docs/71 bosses proposed), ddb659bd (Tess's skills 2-3), 7ac996b2
  (docs/70 16 roster read), 1ce1a1cc (B0), this one (B0b). The 5-hour cap stopped work once (05:10); it resumed by itself.
- Open for the owner: docs/71 section 8's seven questions (the two bosses' designs, order, finale), the six heroes'
  release with their skills (Sable's boss fights fall under the band with her skills: docs/70 16), g3h's shares (docs/70
  14), progression as default (docs/67), the Turkish skill names, a phone test when the phone has room.

---

## 2026-12-09 18:45 - new lead (Claude Opus 5.5), N1: Choirmaster Nine in the simulation

**Özet:** Koro Şefi Dokuz simülasyonda kuruldu (varsayılan kapalı, docs/71 bölüm 11). Dikkatli, ilk kart ve beceriksiz
oyuncu için koşullar geçti; ayakta duran oyuncuya dövüş +3.4 puan kolay geliyor (karar bende/sende). Gönderildi.

- Merged `agent-n1-nine`: `ChoirmasterRule`, `NineCount`, `BellClock.Conduct` / `Ring`, `BellRule.ShelteringPillar`, the
  validator's R4-breath / R4-hush, `NewFloorBossesResearch`; Nine's share 3.5 at B0b's floor 4 (careful fights 53.5 s);
  docs/71's recommended options built (the bell's wave on the ninth beat, no chapel shelter during his fight). Changed by
  docs/71's own rows: phase two's breath 2.5 s (2.0 s left too many cells with no shadow in reach), the toll on Nine
  0.03 (11 % of his health). Seeds 1-2000: careful +0.7, first-card 0.0, clumsy 0.0, standing +3.4 (fails "no easing
  past +1.0"; levers: the downbeat or the feet rule); 0 unavoidable tolls in 3,995 frame-perfect fights.
- Checks: CombatChecks 1,611; Unity filters 50 + 8; gate main vs a0921da3 15 of 17; full Unity gate EditMode 2164/2164,
  PlayMode 653 + the 6 known skips. APK `Builds/Android/Cryptforge-Prototype-a0921da3.apk`, 76,827,851 bytes,
  SHA-256 0A60DE43..., not installed.
- Next without the owner: nothing large; the A1 step (the Astronomer) waits on docs/71's questions.

---

## 2026-12-10 - previous lead (Claude Opus 5.5), handing over again

**Özet:** Oturum yeni bir Claude'a devrediliyor. Son durum main `332ae596`; yapılanlar, açık kararlar ve sıradaki işler
`docs/HANDOFF_2026-12-10.md`'de (12-08 devri hâlâ geçerli, önce o okunmalı).

- Last pushed commit before this entry: `332ae596` (lead-integrate-48 == main == origin/main). Tree clean but for the
  long-standing untracked files. No agents, worktrees, Unity runs or pending pushes.
- Latest APK `Builds/Android/Cryptforge-Prototype-a0921da3.apk` (0A60DE43..., 76,827,851 bytes), not installed.
- This session's auto-resume cron is stopped with this handoff; the new session sets its own if the owner asks.
- Open owner questions: the new handoff's section 5 (docs/71's seven first). Next work: section 6.

---

## 2026-12-10 00:30 - lead (Claude Opus 5.5, the 12-05..08 session again), taking over

**Özet:** Diğer oturumun işini devraldım (main `b2d998a4`). Sen uyurken onay gerektirmeyen işleri sırayla yapacağım;
haftalık kullanım %80'e gelince otomatik duracağım, 05:22'den sonraki 5 saatlik pencere %80'i geçmeyecek.

- Started from `b2d998a4` (lead-integrate-48 == main == origin/main); tree clean but for the long-standing untracked files.
- Read: docs/HANDOFF_2026-12-08.md, docs/HANDOFF_2026-12-10.md, this log. Everything matched the repository (main moved
  from 332ae596 to b2d998a4 by the 12-10 handoff's own entry).
- Owner's rules for tonight: no approvals, downloads, phone work or deletions on C:; stop at weekly 80 %; after 05:22
  keep the 5-hour window at or below 80 %; subagent effort chosen per task; agents' TMP/TEMP on E:.
- Plan: ask docs/71 section 8's questions (A1 waits on them); research without approval - Nine's standing easing
  (+3.4 -> at most +1.0) and Sable's gate-fight length with skills (docs/70 16); integrate with one full gate; if budget
  remains, M3 (floors 4-5 in the scene) behind a development switch.

---

## 2026-12-10 04:35 - lead (Claude Opus 5.5), M3: the new floors as floors 4-5 in the scene

**Özet:** Yeni katlar 4. ve 5. kat olarak oyunda (floors-4-5.txt ile açılıyor; boss'lar şimdilik Warden). Tam test geçti, gönderildi.

- Merged M3 (docs/71 13) as lead-integrate-49, with four test fixes of the lead (the Gardens' horde on the placed floors; the bell and the ash run once the horde is active; the ash view's phase; a frame for LateUpdate).
- Full gate: EditMode 2176/2176; PlayMode 660 + the 6 known skips, one load flake (TheKeeperWalksOnAndItsFallOpensTheStair) passed 16/16 on rerun. APK `Builds/Android/Cryptforge-Prototype-5fe68d46.apk`, 76,835,535 bytes, F1DD0749..., not installed.
- Done and waiting to merge into li50: Sable's gate-fight research (docs/70 17, a proposal, nothing applied), M3's follow-ups (the placed chain's own record; docs/71 13.7). Running: Nine's standing easing, A1 (the Astronomer).

---

## 2026-12-10 06:25 - lead (Claude Opus 5.5), li50: M3's follow-ups and Sable's levers

**Özet:** M3'ün eksikleri (kayıt) ve Sable'ın boss ayarları (öneri, uygulanmadı) eklendi. Tam test geçti, gönderildi.

- Merged M3's follow-ups (docs/71 13.7: `DescentStart.CompletesClimb`, the placed chain's own record) and Sable's gate-boss levers (docs/70 17, at today's values; the proposal - kindling 0 on gate bosses, Volley/Scatter 0.5 - waits for the owner).
- Full gate: EditMode 2187/2187; PlayMode 661 + the 6 known skips. APK `Builds/Android/Cryptforge-Prototype-de0b94fc.apk`, 76,834,931 bytes, 31F34DF3..., not installed.
- Done, to merge next as li51: N1b (Nine's standing easing fixed: FeetReach 1.8, gate weapon scale 2.5; standing +0.23) and A1 (the Astronomer in the simulation; two frame-perfect rows and T5 open). Running: A1b on those rows.
- Note for the owner: the bell's toll on Nine stays at the fitted 3 % (docs/71 11.2), not the 5 % in section 8's text.

---

## 2026-12-10 08:20 - lead (Claude Opus 5.5), li51: Nine's standing easing and the Astronomer's simulation

**Özet:** Dokuz'un ayakta duran oyuncuya kolaylığı düzeltildi; Gökbilimci simülasyonda. Tam test geçti, gönderildi.

- Merged N1b (docs/71 11.11: `ChoirmasterRule.FeetReach` 1.8, his gate weapon scale 2.5; standing +0.23 on 1-2000) and A1 (docs/71 12: `AstronomerRule`, behind `FoundryLevers.NewFloorAstronomer`, share 3.4).
- Full gate: EditMode 2203/2203; PlayMode 661 + the 6 known skips. APK `Builds/Android/Cryptforge-Prototype-ee8e6a63.apk`, 76,843,567 bytes, D2E17593..., not installed.
- Next, li52 (built at 8945fde9, its Unity checks next): N2 (Nine in the scene, docs/71 14) and A1b (the beam's rows fixed, docs/71 12.11; the lead keeps the dwell at 0.4 though the felt row reads 0.40). Running: A2 (the Astronomer in the scene).
- The owner left for work at 08:10 and will direct from there.

---

## 2026-12-10 09:55 - lead (Claude Opus 5.5), li52: Nine in the scene, the Astronomer's beam rows

**Özet:** Koro Şefi Dokuz oyunda (kaba görünüm, floors-4-5.txt ile 4. katın sonunda); Gökbilimci'nin ışın sorunları simülasyonda çözüldü. Tam test geçti, gönderildi.

- Merged N2 (docs/71 14: Nine's count in `WardenSlamService`, the bell conducted by him, `NineView`, `nine_toll` telemetry) and A1b (docs/71 12.11: the light dwells 0.4 s, solid cells shade it, his landings spaced 1 s, T5's bar 3.7). The lead's call: the dwell stays 0.4 though the felt row reads 0.40 (bar 0.5).
- Lead's test fixes: Nine's chapel precondition (past the corner circle the reach reads Ahead); Unity's NUnit has no `Is.AnyOf`.
- Full gate: EditMode 2211/2211; PlayMode 664 + the 6 known skips. APK `Builds/Android/Cryptforge-Prototype-0a5bdd23.apk`, 76,856,479 bytes, EC1F512E..., not installed.
- Next, li53: A2 (the Astronomer in the scene, docs/71 15) and a review's fixes (docs/71 15.8: a boss death's telemetry closed before `run_end`, the sextant spacing from `AttackController.Struck`, killer id `nine_toll`, the views hidden at run end).

---

## 2026-12-10 11:50 - lead (Claude Opus 5.5), li53: the Starved Astronomer in the scene; the review's fixes

**Özet:** Aç Gökbilimci oyunda (kaba görünüm, floors-4-5.txt ile 5. katın sonunda); bir kod incelemesinin bulduğu telemetri ve görüntü hataları düzeltildi. Tam test geçti, gönderildi. docs/23'ün sonunda telefon test listesi var.

- Merged A2 (docs/71 15: `WardenSlamService.Astronomer.cs`, `LensSweepView`, the called tide in `AshTideService`, his lines and telemetry) and the fixes of a read-only review of N2 + A2 (docs/71 15.8): `RunState.Ending` closes the Astronomer's fight, the bell's wave and the ash tide before `run_end` (a boss death's records were lost); the sextant spacing from `AttackController.Struck`; killer id `nine_toll`; the lens and count hidden at run end; Nine's windup at his feet. Accepted: Nine's last wave is cut after his fall (as the floor's own bell).
- Lead's test fixes: the death tests fell the horde enemies near the hero before the hazard's blow; the beam crossing retries a lane turned behind a post and asserts the drawn stop only where the wall is on the beam's centre line.
- Full gate: EditMode 2218/2218; PlayMode 672 + the 6 known skips. APK `Builds/Android/Cryptforge-Prototype-60f74bea.apk`, 76,884,099 bytes, 3FB42DFA..., not installed.
- docs/23 gained "Floors 4-5 and their gate bosses on the phone": the switch, how to get there, what to look at (the Astronomer's felt row first).
- Waiting for the owner: Sable's gate-boss proposal (docs/70 17); the bell on Nine (kept at the fitted 3 %, not 5 %); the felt beam row (kept at 0.4 s dwell, read on the phone).

---

## 2026-12-10 12:20 - lead (Claude Opus 5.5), stopped at the weekly 80 %

**Özet:** Haftalık kullanım %82'ye çıktı (bu oturum boştayken; başka bir oturumun kullanımı), kurala göre durdum. Gecenin bütün işleri main 7a41bb7d'de; çalışan ajan yok.

- Usage at the stop: weekly (all models) 82 %, the 5-hour window 56 %, Fable 8 %; the weekly resets 2026-12-10 17:00 (Istanbul). This session had been idle since 11:50 at 77 %.
- State: main 7a41bb7d = everything of the night (M3 floors 4-5 and follow-ups, Sable's levers, N1b, A1, A1b, N2, A2, the review's fixes); the last APK 3FB42DFA (76,884,099 bytes), not installed. No agents run; the night's worktrees are removed; the auto-resume check is deleted. The main checkout sits on lead-integrate-53 (= main).
- Waiting for the owner: Sable's gate-boss proposal (docs/70 17); the bell on Nine (fitted 3 %, the answer's 5 %); the Astronomer's felt beam row (docs/23's new phone checklist, item 4).
- Next work when the budget allows: floor-1 placements of Nine and the Astronomer under `new-floor.txt` (docs/71 2.8); per-move boss telemetry; the bosses' real art (the owner's look).

---

## 2026-12-12 15:30 - lead (Claude Opus 5.5), li54: Nine's painted set, the two painted plates, twelve skill icons

**Özet:** Senin ChatGPT ile yaptığın işler oyunda: Koro Şefi Dokuz'un gerçek görünümü, Cıva Mahzenleri ve Alaca Bahçeler'in arka planları, yeni kahramanların 12 yetenek ikonu. Tam test geçti, gönderildi. Telefona kurulmadı.

- The owner's art (made with ChatGPT), integrated by the lead: `ENV_Ice_Vault_v1` and `ENV_Gloam_Garden_v1` replaced in place; 12 `UI_Icon_<Skill>_v1` (scaled into the round button by `Tools/ArtReview/import_painted_skill_icons.py`); Choirmaster Nine's 66 sprites (docs/71 16, packed by `Tools/ArtReview/PackBossSprites.py`).
- First full gate failed one stale assertion (`RiftbladeFlowTests` expected the borrowed Shield Rush icon); updated, then a second full gate.
- Full gate: EditMode 2223/2223; PlayMode 672 + the 6 known skips. CombatChecks: 1645/1645. APK `Builds/Android/Cryptforge-Prototype-2ae5ccb3.apk`, 79,459,357 bytes (+2.6 MB), 2CE9F21B..., not installed.
- The masters stay untracked in `ArtDirection/2026-12-12/`. Next: the Starved Astronomer's set from the same pipeline (`starved-astronomer-blender-01`, rendered; integration under way); then floors 4-5's ground, still the greybox grid.
- Waiting for the owner: as in the last report (Sable's gate-boss proposal, the bell on Nine, the felt beam row).

---

## 2026-12-12 16:50 - lead (Claude Opus 5.5), li55: the Starved Astronomer's painted set

**Özet:** Aç Gökbilimci gerçek görünümüyle oyunda; o ve Dokuz artık Muhafız'ın turuncusuyla değil kendi ışıklarıyla parlıyor. Tam test geçti, gönderildi. Telefona kurulmadı.

- docs/71 17: the Astronomer's 66 sprites (the owner's ChatGPT model, 46 frames checked by the lead), `_paintedArt` on his prefab, `BossFeelView.LightOf` (both new bosses wore the Warden's ember through every tell), the boss stills framed at about the phone's zoom.
- Full gate: EditMode 2229/2229; PlayMode 672 + the 6 known skips. CombatChecks last ran on li54 (1645/1645); li55 changes only presentation, art and comments, so it was not rerun. APK `Builds/Android/Cryptforge-Prototype-0bbb2ccb.apk`, 81,591,879 bytes (+2.1 MB), 550AA1B4..., not installed.
- Both new bosses are painted; floors 4-5 are still greybox grids (ground, walls, backdrops: 6 images, a ChatGPT brief offered to the owner).
- Waiting for the owner: Sable's gate-boss proposal, the bell on Nine, the felt beam row.

---

## 2026-12-12 19:40 - lead (Claude Opus 5.5), li56: the Astronomer's final delivery

**Özet:** ChatGPT Aç Gökbilimci'yi akşam yeniden üretmişti; oyundaki artık o son hâli (cam gibi mercek, vuruşta görünen sekstant). Tam test geçti, gönderildi. Telefona kurulmadı.

- li55 had packed a build ChatGPT had not finished (13:55); the final one (18:14, with its REPORT.md) replaces it: 28 of 66 sprites, `VisualTop` and the walk unchanged. Nine's folder was rechecked: unchanged.
- Full gate: EditMode 2229/2229; PlayMode 672 + the 6 known skips; art only, so CombatChecks was not rerun. APK `Builds/Android/Cryptforge-Prototype-4639e05d.apk`, 81,591,407 bytes, 7E71AC50..., not installed.
- Next: floors 4-5's painted stone (six surfaces delivered and accepted, `ArtDirection/2026-12-12/new-floor-surfaces-01`), in work; their objects are briefed (`new-floor-props-01/TASK.md`).
- Waiting for the owner: as in the last report.

---

## 2026-12-12 21:10 - lead (Claude Opus 5.5), li57: floors 4 and 5 in painted stone

**Özet:** 4. ve 5. kat artık gri kutu değil: ChatGPT'nin zemin, duvar ve kenar taşı dokuları iki salona döşendi. Tam test geçti, gönderildi. Telefona kurulmadı.

- docs/66 10: six tiling textures (`Art/Environment/Halls`), `HallSurface` (the pure plan: full north walls, low walls elsewhere, capped rails, the Choir's slanted walls cut straight), `OpenMapView`'s stone meshes, `PlatformMaterialSet.HallFor`. No rule or cell changed. Stills: `Run-NewFloorBossProof.ps1 -Boss ChoirHall | ObservatoryHall`.
- Full gate: EditMode 2238/2238; PlayMode 672 + the 6 known skips. CombatChecks 1653/1653. APK `Builds/Android/Cryptforge-Prototype-22f81258.apk`, 83,214,927 bytes (+1.6 MB), 9407747B..., not installed.
- Next: the two floors' objects (the bell, the pillars, the dome, the telescopes, the forges, the gate, two inlays: 17 pictures delivered and accepted), written on branch `li58-props`.
- Waiting for the owner: as in the last report.

---

## 2026-12-12 22:45 - lead (Claude Opus 5.5), li58: floors 4 and 5's objects

**Özet:** Çan, sütunlar, kapı, kubbe, teleskoplar, ocaklar ve zemin süsleri iki salonda yerinde; çan her çalışta sallanıyor. Tam test geçti, gönderildi. Telefona kurulmadı.

- docs/66 11: 17 pictures from the owner's ChatGPT (Blender), accepted; the pillar reshaped by the lead (it read as an open chest). `HallProps` (the layout on the maps' own solid cells), `HallPropSet`, `HallPropsView` (sorted as actors, thin over the hero behind them, doors that open with the way out), `BellSwing`. No rule or cell changed; no greybox is left on the two floors.
- Full gate: EditMode 2245/2245; PlayMode 672 + the 6 known skips. CombatChecks 1660/1660. APK `Builds/Android/Cryptforge-Prototype-d8e76c26.apk`, 85,284,331 bytes (+2.1 MB), C26534E4..., not installed.
- Next: the four new enemies (Husher, Bell Thrall, Void Moth, Lens Stalker): the design sheets are delivered and accepted with the lead's changes (`ArtDirection/2026-12-12/new-floor-enemies-01`, `TASK-2.md`); Blender part 2 waits for the owner. Their rules are not written: design, simulation and fit first, offered to the owner.
- Waiting for the owner: as in the last report; a phone test of floors 4-5 and both bosses.

---

## 2026-12-13 13:15 - lead (Claude Opus 5.5), li59: floors 4 and 5's four new enemies

**Özet:** Susturucu, Çan Kölesi, Boşluk Güvesi ve Mercek Avcısı 4. ve 5. katta; 5. katın sürüsü artık güvelerden oluşuyor. Tam test geçti, gönderildi. Telefona kurulmadı.

- docs/72: the rules (2-5), the simulation and the fit (8), the scene (7, 9). Fitted: Bell Thrall health 370, Lens Stalker 360, Husher 50, Void Moth 15. Sprites from the owner's ChatGPT (Blender).
- The lead's decision (docs/72 8.11): the Observatory's horde is Void Moths and the Astronomer's sextant hits at x1.5 to give back what that eases. Seeds 1-2000, completion against the floors without the four: careful +0.23, first-card +0.85, clumsy +0.65, standing +0.18 points; every row of the bar passes.
- The development autopilot answers the Thrall's ring and the Stalker's spot; it still does not read the great bell or the ash tide.
- Full gate on d42b39ea: EditMode 2284/2284; PlayMode 675 + the 6 known skips. CombatChecks 1687/1687. APK `Builds/Android/Cryptforge-Prototype-d42b39ea.apk`, 87,745,955 bytes (+2.5 MB), 52D4D540..., not installed. Floors 4-5 stay behind `development/floors-4-5.txt` and have not been played on a phone.
- Delivered by the owner's ChatGPT, not yet judged: the design sheets of seven creatures that replace the floors' lava horde (`ArtDirection/2026-12-13/new-floor-crowd-01`), three weapon icons, Nix's bleed mark and store pictures (`ArtDirection/2026-12-13/icons-and-store-01`).
- Waiting for the owner: Sable's gate-boss proposal (docs/70 17), the bell's toll on Nine, the Astronomer's beam, a phone test of floors 4-5.

---

## 2026-12-13 14:25 - lead (Claude Opus 5.5), li60: painted weapon icons and Nix's bleed mark

**Özet:** Yerçekimi Örsü, Kor Mayınları ve Yakıcı Mızrak ile dokuz geliştirmesinin artık kendi ikonları var; Nix'in kanaması boyalı kesik ve damlayla görünüyor. Tam test geçti, gönderildi. Telefona kurulmadı.

- docs/70 13.2 and 13.5, docs/46 (last section). Art from the owner's ChatGPT (`ArtDirection/2026-12-13/icons-and-store-01`), cut by `Tools/ArtReview/build_upgrade_icons.py` and `build_bleed_marks.py`.
- The icon sheet is 1020x1312 (1.28 MiB ASTC); the earlier 60 sprites keep their ids and pixels. The borrowed, tinted icons (`PlaceholderWeaponIcons`) and the code-drawn rift are deleted.
- The bleed mark: one to three cuts by the wounds pooled on the enemy, a droplet at each tick. 16 KiB.
- Full gate on 1aa79ee1: EditMode 2284/2284; PlayMode 675 + the 6 known skips. CombatChecks: only the SharedWeapon filter was run, 18/18 (no rule changed). APK `Builds/Android/Cryptforge-Prototype-1aa79ee1.apk`, 87,957,565 bytes (+0.2 MB), CD78EF9B..., not installed.
- With the owner's ChatGPT: floor 4's four horde creatures in Blender (`ArtDirection/2026-12-13/new-floor-crowd-01/TASK-2.md`).
- Waiting for the owner: the store picture (A, B or C; the lead recommends B), Sable's gate-boss proposal (docs/70 17), the bell's toll on Nine, the Astronomer's beam, a phone test of floors 4-5, the icons and the bleed mark.

---

## 2026-12-13 15:35 - lead (Claude Opus 5.5), li61: the Choir's own crowd

**Özet:** 4. katta artık kendi yaratıkları yürüyor: Teneke Korist, Körük Irgatı, Tiktak ve Çark Çilekeşi. Can, hasar ve hızları yerlerine geçtikleriyle aynı. Tam test geçti, gönderildi. Telefona kurulmadı.

- docs/72 section 10. They replace the Pollen Wraith and Cinder Mite, the Grunt, the Runner and the Tank on floor 4 only. No balance change: the simulation plays the same bodies, so no climbs were read.
- Art from the owner's ChatGPT (`ArtDirection/2026-12-13/new-floor-crowd-01/choir`), 160 sprites by `Tools/ArtReview/PackNewFloorEnemies.py`, 2.4 MiB on Android.
- Full gate on 335b1e85: EditMode 2297/2297; PlayMode 675 + the 6 known skips. CombatChecks not run (no rule changed). APK `Builds/Android/Cryptforge-Prototype-335b1e85.apk`, 89,134,593 bytes (+1.2 MB), 0722692A..., not installed. Stills: `Tools/ArtReview/Run-NewFloorBossProof.ps1 -Boss ChoirEnemies`.
- With the owner's ChatGPT: `TASK-3.md` in the same folder, the Drudge's back board (it reads as a black slot from behind), then floor 5's Ash Scribe, Arc Hound and Fallen Star.
- Waiting for the owner: the store picture (A, B or C; the lead recommends B), the four Turkish names, Sable's gate-boss proposal (docs/70 17), the bell's toll on Nine, the Astronomer's beam, a phone test of floors 4-5, the icons and the bleed mark.

---

## 2026-12-13 20:31 - lead (Claude Opus 5.5), li62: the Observatory's own crowd

**Özet:** 5. katın da kendi yaratıkları var: Kül Kâtibi, Yay Tazısı ve Düşen Yıldız. Can, hasar ve hızları yerlerine geçtikleriyle aynı. 4. kattaki Körük Irgatı'nın sırtı düzeltildi. Tam test geçti, gönderildi. Telefona kurulmadı.

- docs/72 section 11. They replace the Grunt, the Runner and the Tank on floor 5 only. No balance change: the simulation plays the same bodies, so no climbs were read. No creature of floors 1-3 is left on floors 4 and 5.
- Art from the owner's ChatGPT (`ArtDirection/2026-12-13/new-floor-crowd-01/observatory` and `choir-fix-01`), 120 new sprites and the Drudge's 40 again by `Tools/ArtReview/PackNewFloorEnemies.py`, 2.2 MiB more on Android. `TASK-3.md` is done; ChatGPT has no open task.
- Full gate on 4d497b25: EditMode 2306/2306; PlayMode 675 + the 6 known skips. CombatChecks not run (no rule changed). APK `Builds/Android/Cryptforge-Prototype-4d497b25.apk`, 90,282,003 bytes (+1.1 MB), C6CEB720..., not installed. Stills: `Tools/ArtReview/Run-NewFloorBossProof.ps1 -Boss ObservatoryEnemies|ChoirEnemies`; the Fallen Star is in none of them yet.
- Waiting for the owner: the store picture (A, B or C; the lead recommends B), the seven Turkish names, Sable's gate-boss proposal (docs/70 17), the bell's toll on Nine, the Astronomer's beam, a phone test of floors 4-5, the icons and the bleed mark.

---

## 2026-12-13 21:15 - lead (Claude Opus 5.5): the arena server goes to a second session

**Özet:** Sahibin ikinci Claude hesabı arena sunucusunu yazacak. İş listesi ve kurallar docs/73'te. O hesap PR açar, lead inceler ve birleştirir. Oyunda hiçbir şey değişmedi.

- `docs/73_SERVER_PLAN.md`: 16 tasks, `Server/` only, worktree `E:/Cryptforge-server` (sparse), branches `srv/NN-...`. Nothing is deployed, no account is opened, nothing is bought; the first release does not need it.
- Checked before handing over: an ASP.NET Core process on .NET 9 hosts `Cryptforge.Arena` unchanged, with SQLite, from packages already cached on this machine; the rules' hash is the phone's (1AF9F58A1ED37422).
- For the lead: `main` now also moves on GitHub when a PR is merged there, so fetch and merge `origin/main` into the working branch before every push. A PR that touches only `Server/` needs no Unity gate; read it, run `dotnet test Server`, merge with a merge commit.

---

## 2026-12-14 21:30 - lead (Claude Opus 5.5): the arena server's first list merged, a second one written

**Özet:** İkinci hesap 16 işin hepsini bitirdi. Kodu okudum, testleri çalıştırdım, hepsini ana dala aldım. Bulduğum hatalar ve yeni işler docs/73 bölüm 5'te (9 iş). En önemlisi: arenaya dört yeni kahramanı eklemek. Oyunda hiçbir şey değişmedi.

- PRs 1-6 merged (6 holds tasks 06-16 in one). `dotnet test Server`: 230 passed here and on GitHub. Load tool at 32, 256 and 800 concurrent players: 15,000 fights, 0 failed, about 700 a second. Only `Server/`, `.github/workflows/server.yml` and docs moved, so no Unity gate was run.
- Found while reading, five of them shown by probe tests (docs/73 task 17 and the league rules): 503s in no metric, a disk error in a background job stops the host, `admin restore` keeps a copy without the WAL, a mistyped database path makes a new one, rivals' points fall.
- Decided for the worker: rival points and the promotion floor, the save quota, the trusted proxy and the metrics port.
- Task 23 adds Nix, Orr, Tess and Sable to the arena core as a second table; today's table and its pins must not move. Those PRs touch `Assets/`, so they need `.meta` files and a full gate from the lead.

---

## 2026-12-16 23:30 - lead (Claude Opus 5.5), li63: the second account's lists two and three merged

**Özet:** İkinci hesabın açtığı 35 PR (#7-#41) incelendi ve hepsi main'e alındı: sunucu, arena, başarımlar, kayıt, telemetri, mutasyon testleri ve sayfalar. Dört PR'ın eksikleri yeni listeye (docs/73 bölüm 7, görev 40-55) yazıldı. Oyunun dengesi değişmedi. Tam test geçti, gönderildi. Telefona kurulmadı.

- The PRs were read by six review passes (server, arena, achievements/telemetry/mutants, code review and words, balance, save). Verdicts are on each PR as `[lead]` comments. #19 (a Lost-state bug), #36 (v4 passives fire on any weapon; codec kind 16), #25 and #32 merged with their fixes as follow-up tasks 40-45 in docs/73 section 7.
- Lead fixes on the way in: the research copy of the horde target (`FoundryHordeTuning`) now rounds to a float before the cast, as `HordeDirector` does since #21 (Mono only); `combat-checks.yml` also runs when the data its tests read changes; the .meta files for the worker's new scripts; lead notes in docs/77 (the Warden x1.3 fails docs/56) and docs/74 (v4 passives).
- Checks on 2b9296cd: full gate EditMode 2314/2314; PlayMode 675 + the 6 known skips. CombatChecks 1758/1758, Server 270/270. APK `Builds/Android/Cryptforge-Prototype-2b9296cd.apk`, 90,344,755 bytes (+0.06 MB), A693BBE5..., not installed.
- Waiting for the owner: the achievement rewards (badge only?), the Beaconkeeper's ten achievements, the Turkish lines in docs/81, the store picture (A, B or C; the lead recommends B), the seven Turkish names, a phone test of floors 4-5.

---

## 2026-12-17 04:40 - lead (Claude Opus 5.5), li64: the loot ledger, and the first step of leaving a climb and coming back

**Özet:** Kaldığın kattan devam etme işinin iki parçası main'de. Birincisi, yeniden başlayan bir katta eşyaların ve kapının parasının iki kez bankaya girmesini engelliyor (ikinci hesabın görev 40'ı). İkincisi, geliştirici anahtarı açıkken her kapıda kayıt yazıyor ve koşu bitince siliyor. Oyuncunun gördüğü hiçbir şey değişmedi. Tam test geçti, gönderildi. Telefona kurulmadı.

- Task 40 (docs/73, docs/75 section 8): the profile keeps `(climbSeed, climbLootMoments, climbGateFloor)` within version 6. A replayed floor banks neither its items nor its gate twice; a fresh climb on the same seed banks again; an older profile banks everything. The worker pushed the branch but opened no PR and went idle at 01:18; the lead reviewed, gated and merged it, and docs/73 7.3 tells the worker to go on with 41.
- Resume step 1 (docs/75 section 9), behind `development/resume.txt` only: `CombatSetup` writes the climb's checkpoint at every Descend after the gate's deposits, clears it as a run starts and on `Run.Ending` (before the run-end deposits), and a failed write leaves none. The state is `Core/ClimbStateData` (JSON). Nothing resumes from it yet: step 2a (the state restored exactly, proven in the simulation) is being built on `lead-resume-b`.
- docs/80 e2 checked: the open map's developer letters are never drawn on floors 4-5 (their stone is complete), only on a development open map.
- Checks on 7b112bcd: full gate EditMode 2314/2314; PlayMode 677 + the 6 known skips (2 new: ClimbCheckpointFlowTests). CombatChecks 1765/1765. APK `Builds/Android/Cryptforge-Prototype-7b112bcd.apk`, 90,349,719 bytes, D1037036..., not installed.
- Waiting for the owner: where the offer to resume is shown (before the menu, or the gear kept in the checkpoint; docs/75 section 7), the achievement rewards, the Turkish lines in docs/81, the store picture, the seven Turkish names, a phone test of floors 4-5.

---

## 2026-12-17 07:40 - lead (Claude Opus 5.5), li66: leave a climb and come back (development switch), and the profile under fire

**Özet:** Telefon kapanınca ya da uygulama öldürülünce koşu, son indiği kattan aynen devam edebiliyor: seviye, altın, silahlar, kartlar, can ve statlar korunuyor, hiçbir şey iki kez bankaya girmiyor. Şimdilik yalnızca geliştirici anahtarıyla (development/resume.txt) açık; oyuncuya ne zaman ve nerede sorulacağı senin kararın. Profil kaydına tek bayt bozulmaya karşı doğrulama eklendi. Tam test geçti, gönderildi. Telefona kurulmadı.

- Resume step 2a (docs/75 section 10): every pure class of the run captures and restores its own state (`<Class>.Resume.cs`); the lead chose the state itself over a replay of the picks, so stat sums come back by their bits. The simulation proves it: a climb cut at any gate and restored into a fresh run ends as the uncut one, 8,664 cuts over six heroes and 200 seeds, none differing (`ClimbRestoreTests`, `ClimbRestoreResearch`).
- Resume step 2b (docs/75 section 11), behind `development/resume.txt`: `CombatSetup.Awake` reads the checkpoint first and resumes at its floor with its hero, tier and seed, `RunBank(resumedClimb: true)` and the restores in order; a damaged or foreign checkpoint starts a fresh run with one warning; a map the player chose drops it; without the switch nothing changes and the file is left alone. Not carried yet: telemetry (a resumed run logs nothing), a chest left closed at the gate, report-only counters. Step 2c (a foundry resume test and a `run_resume` event) is being written.
- Task 53 (docs/73), done by the lead with Unity: `ProfileUnderFireTests` cut, flipped and killed the profile's writes; one changed byte read a state never written 7 times in 1,503 (a gold digit, the `gold` key, the version). `ProfileStore` now seals its writes with `SaveCheck` and skips a copy whose check fails for the backup.
- Checks on a36e741d: full gate EditMode 2319/2319; PlayMode 680 + the 6 known skips (5 in `ClimbCheckpointFlowTests`). CombatChecks 1773/1773. APK `Builds/Android/Cryptforge-Prototype-a36e741d.apk`, 90,373,991 bytes, A3AFA12F..., not installed.
- Waiting for the owner: where the offer to resume is shown and whether gear may change before a resume (docs/75 section 7), the achievement rewards, the Turkish lines in docs/81, the store picture, the seven Turkish names, a phone test of floors 4-5. The worker has been idle since 01:18.

---

## 2026-12-17 15:30 - lead (Claude Opus 5.5), li69: the fourth list finished by the lead, and the resume feature completed behind its switch

**Özet:** İkinci hesap dün gece durunca dördüncü listenin kalan işlerini (41-55) paralel ajanlarla bitirdim. Devam etme özelliği tamamlandı: dökümhane katı, telemetri ve inceleme düzeltmeleri dahil; hâlâ yalnız geliştirici anahtarıyla açık. Duraklatmada "Devam"a çift dokununca yeteneğin boşa gitmesi düzeltildi. Simülasyon yaklaşık iki kat hızlandı. Tam test geçti, gönderildi. Telefona kurulmadı.

- Resume (docs/75 sections 12-14, behind `development/resume.txt`): a foundry climb with several weapons, tomes and the pit resumes exactly (`FoundryClimbResumeFlowTests`); `run_resume` replaces a second `run_start` and the run's counters, times and install run cross the kill, so `run_end` reports the whole climb and DevicePull/Pull-DeviceEvidence read it as one run. A review found a gate's gold and loot banked in two saves and a replayed floor's Extract banking again: `RunBank.SecureGate` now banks a gate in one save, a run's end banks nothing of a gate already banked, an ended climb is marked in the ledger, and a checkpoint with the Outworks channel open is refused.
- docs/80 f1 fixed: for 0.3 s after the run thaws (Resume, a level-up's card) skill and jump presses are dropped, so a double tap does not spend a skill.
- docs/73 tasks done by the lead: 41 (arena shared weapons: own-weapon passives, pin 0.25 s + 1.8 s immunity, turned blows do not control, mines at the foe, codec v3; v4 re-pinned 072A45A363A33FE6, v2/v3 pins unchanged; balance goals still missed), 42 (server review points, T36), 43 (achievement engine: a late event of a run left no longer wipes counters), 44 (closed-test report), 45 (mutation tool), 46 (pages), 48 (simulation ~2x faster, every report byte-identical), 49 (rule clock follows the horde by default; no cohort moves), 50 (achievements from telemetry, same as the simulation on 1,200 runs), 51 (local arena for six heroes behind a switch; a replay bleed bug fixed), 52, 53, 54, 55 (mutants, partial). Task 47 is partial: the levers and docs/82 are in, the g3h read is not.
- Checks on fdbab08d: full gate EditMode 2329/2329 (962 s, was ~1900); PlayMode 685 + the 6 known skips. CombatChecks 1845/1845, Server 287/287. APK `Builds/Android/Cryptforge-Prototype-fdbab08d.apk`, 90,462,023 bytes, F3E65778..., not installed.
- Waiting for the owner: where the resume offer shows and the gear question (docs/75 section 7); 33 draft rows in Strings.txt, part of docs/83's 176 (30 for the arena's six heroes, shown only behind its switch; 3 death lines); achievement rewards and whether One More Page and Hard as Iron are too easy (docs/76); the arena's shared-weapon balance decisions (docs/74 section 11); the store picture, the Turkish names, a phone test of floors 4-5.

---

## 2026-12-17 17:30 - lead (Claude Opus 5.5), li70: the review fixes, the six-hero arena in the scene, and the fifth list

**Özet:** Sonuç ekranı artık 4.-5. katta çanı, külü ve ışını ölüm sebebi olarak gösteriyor. Altı kahramanlı arena geliştirici anahtarıyla (arena-six.txt) oyuna bağlandı. Arayüz incelemesinin bulguları düzeltildi; telemetri boss'un verdiği hasarı yazıyor. İkinci hesap için beşinci iş listesi (56-70) docs/73'te. Tam test geçti, gönderildi. Telefona kurulmadı.

- The result screen names floor 4-5 hazards (bell, ash, lens beam) as the cause; three keys with docs/83's drafts, the owner reviews them.
- docs/80 f2-f5 fixed (the danger readout's first reading, the arena's development entry, the movement word's fit) and b1's long failure (the telemetry store counts what a failed write already wrote); f6 is not reachable today (every hero is playable in a development build).
- The six-hero arena wired behind `development/arena-six.txt` (docs/74 section 12): a 3x2 card grid, bleed numbers, rivals' weapons; the two-card page unchanged without it.
- `boss_end` carries `boss_harm` and `boss_slam_hits`, so The Unbroken Watch is read from telemetry; the mutation work's loose ends (the Ward test and twenty more kills).
- docs/73 section 8: the fifth list (56-70) for the worker, with the day's review leftovers (8.8).
- Design proposals for the owner (ArtDirection/2026-12-17, not committed): the resume offer (A/B/C), the achievements UI, the six-hero arena page, the result and lock-hint Turkish, a Turkish review of 230 draft lines, the HUD readability audit, the first ten minutes, the store copy.
- Checks on 74aebd18: full gate EditMode 2335/2335; PlayMode 695 + the 6 known skips. CombatChecks 1866/1866, Server 287/287. APK `Builds/Android/Cryptforge-Prototype-74aebd18.apk`, 90,493,779 bytes, 9CAFEB00..., not installed.
- Waiting for the owner: the resume offer (A, B or C; the lead and the designer recommend A) and the Anvil before a resume (recommend no); the achievements' rewards (recommend badges only) and the page's place; the arena page (B now); the Turkish lines (docs/83, the tr-review page); the store picture; a phone test.

---

## 2026-12-17 19:50 - lead (Claude Opus 5.5), li71: the floor-five crash fix, the server review fixes, the arena pin and the achievement tiers

**Özet:** 5. kattaki bir dalganın oyunu çökertebildiği hata düzeltildi (dalga artık her zaman yer buluyor). Sunucu incelemesinin bulguları düzeltildi: bulut kayıtları 90 günde silinmiyor, hesap açma sınırı daha adil. Arenada uzun sersemletme bekleyen örs sabitlemesini temizliyor. Başarımlar artık zorluk kademesi ve "yeni" işaretini taşıyor. Belgelerde 28 düzeltme yapıldı. Tam test geçti, gönderildi. Telefona kurulmadı.

- OpenMap.PlacePack: a wave whose ring has no floor in sight (seed 1706, an Observatory pocket on floor 5) no longer throws; the slot is drawn in.
- Server review fixes: a save upload keeps a saves-only account alive (no deletion at 90 days), retention asks its rule again inside each delete, a refused one-time code is not resent, a client hang-up is logged 499; account creation counts the /64 (10/h) and gives the /48 its own budget (150/h); RenewSecret writes only its own account; the event log stays version 2 unless a kind needs 3.
- Arena v4: a longer daze that replaces a pending Anvil pin clears the pin.
- Achievements UI data: a tier on every achievement (AchievementTier) and seen ids (MarkSeen / IsNew; AchievementSave version 2).
- Review fixes: the telemetry store's torn line after a failed first append, the replay gets the arena's rules, RunTelemetryBridge unsubscribes by reference.
- Docs: the audit's corrections across docs/73-83 and the handoff's owner list.
- Checks on 4bf9909a: full gate EditMode 2338/2338; PlayMode 695 + the 6 known skips (one flaky frost-allocation test failed once under load, passed alone and in the rerun). CombatChecks 1875/1875, Server 297/297. APK `Builds/Android/Cryptforge-Prototype-4bf9909a.apk`, 90,499,483 bytes, CFE52DE4..., not installed.
- Waiting for the owner: unchanged from li70 (the resume offer, the achievements' rewards and page, the arena page, the Turkish lines, the store picture, a phone test).

---

## 2026-12-22 - lead (Claude Opus 5.6), the night's work, li72 (NOT on main, Unity not run)

**Özet:** Bu gece yazılan her şey bu bilgisayarda `lead-integrate-72` dalında birleşti; derleme, kural testleri ve sunucu testleri
temiz. **Unity'de hiçbiri denenmedi:** lisans 18 Aralık'ta doldu, yenilemek için Unity Hub'ı açıp giriş yapman gerekiyor. Yeni özellikler
anahtarların arkasında kapalı duruyor. Karar sayfası: `ArtDirection/2026-12-22/sabah-kararlar.html`, metinler:
`ArtDirection/2026-12-22/onay-turkce.html`.

- **Branches.** `lead-integrate-72` (code at 8fa5905c) holds everything. `lead-main-safe` (checked out in the gate worktree b) holds the part without `Assets/` (Server, Tools,
  docs) on top of origin/main a644a8ab; the push to main was refused by the session's permission check, so both are local.
- **Checks on li72:** compile check 0 errors, 0 warnings; CombatChecks 2248/2248 on 8fa5905c (2330 listed, 82 run by hand only); Server 413/413, TelemetryReport 48 and one skip by design. **Unity EditMode, PlayMode and the APK: not run.**
- **Behind a switch, off:** `achievements.txt`, `first-run.txt`, `hud-clear.txt`, `sound.txt` (silent until the Audio module is in
  Packages/manifest.json), `settings.txt`; the resume offer and the resume's loose ends behind `resume.txt`; arena page B behind
  `arena-six.txt`.
- **Not behind a switch:** docs/86 section 3 lists all of it, 16 rows with a one-step phone check each. The largest: bigger touch areas, the
  fit on tablets and 16:9 screens, `ProfileStore.Load` finishing an interrupted write and setting a damaged file aside.
- **Reviews:** docs/80 sections (g) to (j). The worst find was live code of the same night (i5: a damaged main file put over a good backup).
- **Server:** third attack, 19 finds fixed; account deletion and a new Play Games link need the secret; reads never wait on a writer;
  numbers and the small-machine table in Server/README.md.
- **When the license is back:** docs/86, in its order. Then the whole gate with `Tools/Run-UnityGate.ps1` (new, never yet run to its
  end) and the APK.
- **Research read, nothing changed in the game:** boss band candidate C with floor 1's softer pit (docs/82 9.6, waits for one confirming read on 32001-35200),
  the arena's shared weapons (docs/74 section 13), the whole climb's levers (docs/77 section 4).
- **Tests of the tests:** `Tools/Mutants` now covers the server, the report tool, `DuelCore`'s v4 lines and all of `ArenaRules` and
  `ArenaResolver`; docs/73 section 9.1 says what is left.
- **Waiting for the owner:** the license; the push of `lead-main-safe`; 21 decisions and 204 lines of Turkish on the two pages above.

---

## 2026-12-23 03:23 - lead (Claude Opus 5.6), li72 on main: the owner's 26 decisions, and the first whole Unity gate since 17 December

**Özet:** Unity yeniden çalışıyor ve bütün testler geçti; bir haftadır bu bilgisayarda bekleyen oyun kodu ana dala gönderildi. Onayladığın her
şey artık oyunun kendisinde: dört yeni kahraman, 4. ve 5. kat, altı kahramanlı arena, 2. ve 3. katın kendi sürüleri, yarım kalan tırmanışa
dönüş, yeni oyuncu ipuçları, başarımlar, ayarlar sayfası. Telefona hiçbir şey kurulmadı. Türkçe metinlerin onayı ve seslerin dinlenmesi sende.

- **On main:** everything the report of 2026-12-22 lists, and since then: the owner's 26 decisions (docs/95) carried out; the skill poses,
  the busts and the five floors' decor; floors 2 and 3 with their own hordes and yard things; near goals and the trial of the day behind
  `goals.txt` and `daily.txt`; the Audio module; the native libraries uncompressed in the APK.
- **What ships without a switch now** (`DevelopmentStart.Shipped`): the resume offer, the first-run hints, the achievements, the settings page,
  Nix, Orr, Tess and Sable, the three shared weapons, floors 4 and 5, and the arena of six heroes. "off" in the switch's file still turns
  each off in a development build.
- **The arena** (docs/74 section 15) is table version 6: layout B, a second damage coefficient for each hero with a shared weapon, no Ember
  Mines. No build of 460 wins more than 59.6 %. Two decisions of the lead with it: every weapon the table gives a hero is open to every
  player, and Orr's bank does not fill with a shared weapon in hand. Ten of 190 pairs are still decided before they start, nine of them
  Orr with his Saw. A server for this build has to run `Server:Rules=release`; its default is still `current`.
- **Found by running the scenes for the first time, and fixed:** a long frame swallowed Sable's light; the hero choice did not
  hold six cards in one row (two rows now); the Anvil showed the new heroes' weapons by their ids; Sable could not be opened on a run whose
  floor 3 had no elite in reach (now floor 3's own elite); the result did not say that a hero had opened; floor 3's card called itself the
  last; the frost and the melt between floors made one object again after each collection. The rest were the tests' own: a clock's plate
  read before it was drawn, a portrait from before the busts.
- **The gate itself:** `Tools/Run-UnityGate.ps1` named the by-hand measurements too, which play for hours. It leaves them out now and says so.
- **Memory:** only the hero a run draws is loaded (docs/84): about 27 MB less with six heroes.
- **Checks on 4a57458d:** CombatChecks 2364/2364 (2448 listed, 84 run by hand only); Unity EditMode 2615/2615; PlayMode 793/794. The one that
  failed counted memory at the wrong moment; its class and two more were played again on ad64ef1e, which changes tests and two comments, and
  all pass. Server 414/414 (on the arena's branch). APK of ad64ef1e
  (`Cryptforge-Prototype-ad64ef1e.apk`): 138,820,566 bytes, SHA-256 `F4ABA949759801755075E2C558F17989116CFCDACCBE7CE232882A6C2D5E4211`,
  its 5 native libraries stored as they are and 16 KB aligned; not installed.
- **Not proven:** the uncompressed native libraries have never been started on a phone (one start is enough); nobody has listened to the sounds,
  so they stay behind `sound.txt`; `hud-clear.txt` and the compressed enemy sprites wait for a look on a phone.
- **Not on main:** the two new maps with their bosses (`lead-n-harbour`), and the softer gate bosses (their confirming read is running).
- **Waiting for the owner:** the 204 and 74 lines of Turkish and tonight's new ones; a phone; the sounds.

---

## 2026-12-23 04:50 - lead (Claude Opus 5.6), the screens as players get them

**Özet:** Oyuncunun gördüğü bütün ekranları iki dilde taradım. Tek hata çıktı: seviye kartlarında uzun açıklamaların sonu kesiliyordu,
düzeldi. Karakterlerin altındaki gölge de artık yumuşak; dört sert basamaklı eski hali boyalı karakterlerin altında iri piksel gibi
duruyordu. Bütün testler yeniden geçti. Telefona hiçbir şey kurulmadı.

- **On main since 9d199f8a:** the level-up cards' text may go down to 22, as the forge's does, so the shared weapons' long lines show whole
  (`ChoiceCardsFlowTests.EveryCardShowsAllItsWordsAmongThree`); `ShippedScreensTests` opens every screen a player can, in both languages,
  with every shipped feature on, and finds no other cut word; the contact shadow under every body is 128 x 64 and smooth in place of
  32 x 16 in four steps, as wide and as dark as before; two of the sound tests no longer lean on an earlier test's warning.
- **Tools:** the Anvil's capture shows a bag of all nine items; `Build-Release.ps1` runs beside a Unity that has another checkout open.
- **New page:** docs/96, everything that waits for a phone in one session of about 45 minutes, with the owner's part in Turkish.
- **Checks on 8f168b05:** CombatChecks 2365/2365 (2449 listed, 84 run by hand only); Unity EditMode 2616/2616; PlayMode 804/804; APK `Cryptforge-Prototype-8f168b05.apk`, 138,820,202 bytes, SHA-256 `C824F3173071FD4D7638E93E0E7681C3657C35A3543158A1172E1956F53F3DDF`, its 5 native libraries stored as they are and 16 KB aligned; not installed.
- **Still as in the report above:** not proven on a phone, not on main, and waiting for the owner.

---

## 2026-12-23 06:37 - lead (Claude Opus 5.6), floor 5's ash, the release texts, the name-and-icon tool

**Özet:** 5. katta düşmanlar artık külün içinden çıkmıyor. Kapalı testin yazıları (mağaza açıklaması, yaş formu, gizlilik metni, test
talimatı) oyunun bugünkü haline göre düzeltildi; hâlâ taslaklar, onayını bekliyorlar. Seçtiğin adı ve simgeyi oyuna takan tek komut hazır
ve bir deneme sürümünde sınandı. Bütün testler geçti. Telefona hiçbir şey kurulmadı.

- **On main since 81c22841:** `AshTideService` names its ash to the encounter, so on floor 5 no enemy steps out of it (the simulation always
  refused such spots; a small, deliberate change of play, tested in `NewFloorsFlowTests`); `Licences.txt` names Enlighten and smol-v; the
  multi-run soak can play the game as players get it (`soak-shipped.txt`); `Tools/Set-AppIdentity.ps1` puts the name under the icon, and
  the icon, into the Player settings (tried in a spare checkout and on an APK; nothing is set, both wait for the owner).
- **Texts (docs only):** an independent check of `StoreListing/`, `docs/store/` and docs/96 against the code. Right: nothing is sent, no
  permission, no ads, no purchases. Corrected: heroes, floors and bosses; "no blood" (the Riftblade's bleed marks); the steps for Google's
  reviewer; where "Delete my data" is; a kept run does not open in another version. All are drafts for the owner.
- **Checks on 40a8463c:** CombatChecks 2365/2365 (on ecd787ef: what came after it is an Editor script, a tool and docs); Unity EditMode
  2616/2616; PlayMode 804/804; APK `Builds/Android/Cryptforge-Prototype-40a8463c.apk`, 138,820,538 bytes, SHA-256 8DB26CF31367D6A731DB9F9F49F51D3066F83AE8C4CB61D845A73264388328F1. The phone session keeps docs/96's pair (8f168b05).
- **Waiting for the owner's yes, on local branches:** the painted effects of three weapons and three heroes (whole gate passed on
  e3730e72; since then the falling anvil sorts with the actors); the two new maps' first floors (`HeldContent` leaves their files out of a
  release until `DevelopmentStart.MapsShipped`); the softer gate bosses with floor 1's pit (their confirming read is still running).

---

## 2026-12-23 08:25 - lead (Claude Opus 5.6), the build with everything, films of the new maps

**Özet:** Onay bekleyen her şeyi (iki yeni harita, boyalı efektler) bugünkü oyunla birleştiren bir sürüm hazır ve bütün testlerden geçti;
telefona kurulmadı. Yeni haritaların kısa filmleri karar sayfasında. Haritalar indirmeyi 94 MB'tan 120 MB'a çıkarıyor ve kareleri kuleden
hafif. Ana dalda oyunun kodu değişmedi.

- **On main since 40a8463c:** no game file. GitHub's own check runs green again (63991092): its folder list had missed what the tests read
  since 2026-12-17. `Tools/Build-PrivacyPage.ps1` makes the privacy page of both languages once the owner gives a name and an address.
- **The build with everything** (`lead-n-all`, c8cf9f11): today's game, `lead-n-fx` and `lead-n-harbour`. Unity EditMode 2900/2900; PlayMode 836/836;
  APK `Builds/Android/Cryptforge-Prototype-c8cf9f11.apk`, 167,970,678 bytes, SHA-256 `1230CDED8A0668319D31AA8F4EAB369111F861CFB216A6ED201AF528758979D1`; not installed. docs/96 on that branch
  has the three steps more for it.
- **The new maps, measured** (docs/94 on `lead-n-harbour`): the download is 93.5 MB at most without sounds and maps, 94.4 with the sounds, 120.1
  with both maps; a frame on either map sets fewer draw calls than the Tower's first floor with nearly twice the crowd; five runs in a row, the
  maps by turns, leave the same memory each time. `Run-PhoneCapture.ps1 -Capture MapClips` films them.
- **The Tower, eight climbs in a row as players get it** (docs/84 section 4): eight wins with the six heroes by turns, and the memory at the end is the same within what a hero's art takes.
- **Waiting for the next whole gate, on `lead-n-cards`:** a locked tier card's words keep clear of their frame (its 23 screen tests pass).
- **The softer gate bosses:** their half of the confirming read is done, today's half and the check of the read itself are still running.

---

## 2026-12-23 11:10 - lead (Claude Opus 5.6), the softer gate bosses are confirmed and in the game

**Özet:** Kapı patronları artık daha uzun dayanıyor ama daha hafif vuruyor; birinci katın lav çukuru da yarı yarıya zarar veriyor. Taze 57.600
tırmanışlık ölçüm bunu doğruladı: acemi oyuncu 100 seferde 59 yerine 73 kez bitiriyor, dikkatli oyuncuda 97'den 98'e çıkıyor. Bütün testler
geçti. Telefona hiçbir şey kurulmadı.

- **On main since 40a8463c** (docs/95, decision 20: both, if confirmed): the five gates' health and blows, Sable's Bow and skills at three
  quarters on a gate boss, floor 1's pit at .05 (docs/82 section 9.7). A locked tier card's words keep clear of their frame.
- **The confirmation** (docs/82 section 9.8, seeds 32001-35200, read once): careful +0.54 points, first-card +1.90, clumsy +13.94, all inside
  docs/56's bar; the careful P50 of all 30 gate fights is 45.3 to 60.6 s (10 of 30 were in the band before). The merged code plays the confirmed
  game row for row. docs/57's 60 % limit for the clumsy cohort gives way to the owner's yes. The next fresh block starts at 35201.
- **What hangs on it, read again:** the economy keeps its pace (gold an hour within 3 %, docs/79); every one of the next 400 daily trials is met
  by at least one of three pilots (docs/89).
- **Checks on a7d94d40:** CombatChecks 2366/2366 (2450 listed, 84 run by hand only; on 261b035c, since then docs and one test's sample); Unity
  EditMode 2617/2617; PlayMode 811/811; APK `Builds/Android/Cryptforge-Prototype-a7d94d40.apk`, 138,820,822 bytes, SHA-256
  `9FB8ADA84C2E0EBDFAC87A8BF7E7463FB714C8C6986668954AC506B32CE2FC96`; not installed. The first gate had failed one test, whose sample was two seeds: on the Editor's
  Mono the dash's guard met no strike in either. It reads twenty now.
- **Not in the game yet:** Sable's texts do not say that a boss takes three quarters; the four lines wait on the owner's third text page.
- **On `lead-n-all`:** the same bosses beside the painted effects and the two maps. The maps' own bosses keep their numbers; Sable's fights with them
  are in the band now, and her clumsy players pay 3 to 4 points for it (docs/93 section 12, open for the maps' next round).

---

## 2026-12-23 12:19 - lead (Claude Opus 5.6), the painted effects are in the game; the owner's sixteen decisions

**Özet:** Yeni silahların ve dört yeni kahramanın boyalı efektleri artık oyunda; bütün testler geçti. Kararların docs/97'de. Oyunun adı,
simgesi ve panelleri değişiyor; mağazada tek bir karakter öne çıkmayacak. Telefona hiçbir şey kurulmadı.

- **On main since 8d7c5f4c:** the painted effects of the new weapons and of the four new heroes (`lead-n-fx`, docs/97 decisions 3 and 4); no rule and
  no number changes. docs/97 holds the sixteen decisions of 2026-12-23 and what follows from each.
- **Checks on 5c19a998:** Unity EditMode 2622/2622; PlayMode 811/811; APK `Builds/Android/Cryptforge-Prototype-5c19a998.apk`, 139,192,746 bytes,
  SHA-256 `A2991353D7CF59CAC4166D60C34A8F9D33037425DAF2E078C41546EAE8A79B67`; not installed. Since then docs and tools only.
- **`Tools/Build-Playtest.ps1`:** a build to play in a window on a computer, with the mouse as the finger and the keyboard for walking and the skills.
  Its two sources go into a disposable checkout for the build and out again, so no release can carry them.
- **Being drawn for the owner to choose from:** three looks for the battle's panels, a livelier Vanguard (run, strike on the run, turning, the flash
  when hit), a wallpaper with all six heroes and icons without a single hero.
- **Still open:** the owner's answers on the sounds and on the Turkish texts, the package name, whether the two new maps go into the first closed
  test (no answer: they stay out).
