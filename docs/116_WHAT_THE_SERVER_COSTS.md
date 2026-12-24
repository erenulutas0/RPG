# 116 - What the server costs, and where its data may lie (2026-12-24)

LIST-6 task 88: from an empty Linux machine to a running server, on paper; what it costs at 100, 1,000, 10,000 and 100,000
daily players on three kinds of host (a rented machine, a managed platform, a game backend service); and what Turkish law asks
about where the data lies.

All of it was reading only. No account was opened, nobody was signed in to, nothing was downloaded to install, no form was filled,
nothing was deployed. The server's numbers are from main at 1671b2da.

**Labels.** **[M]** measured by the repository's own tools. **[L]** a list price, read on the provider's page on 2026-12-24.
**[E]** my estimate (a list price times my usage model, or a model of my own). Every price is monthly.

**Money.** The Turkish central bank's bulletin 2026/242 of 23.12.2026 ([today.xml](https://www.tcmb.gov.tr/kurlar/today.xml), read
2026-12-24): USD 51.4918 TL, EUR 55.0096 TL (forex selling), EUR/USD 1.0683. Turkish hosts' own pages used 1 $ = 51.49 TL.

**I am not a lawyer.** Section 6 is an engineer's reading of the primary texts, for the owner to take to a lawyer, as
`Server/PRIVACY.md` already plans.

## The short answer

- **Cheapest that works with the server as it is:** one Hetzner machine in Germany, about **€8-24 a month up to 10,000 daily players**
  and **about €157 at 100,000** (the disk drives the size there), plus €3-11 for a copy of the backups elsewhere. A Turkish VPS costs 1.5-3
  times more at list prices (Turhost), or about the same (Natro, Radore), and keeps the data in Turkey.
- **Managed platforms:** Fly.io keeps SQLite (its volume is a local NVMe disk), at about the price of a VPS. Azure App Service does not:
  its persistent disk is a network share, and SQLite's WAL "does not work over a network filesystem". There the store must move to a
  managed database (PostgreSQL), about $32 at 100-1,000 players and $450 at 100,000.
- **Game backend services** (Unity Gaming Services, PlayFab) are the cheapest at 100-1,000 players (UGS: $0-1) and the dearest at
  100,000 (UGS about $770, PlayFab about $1,600). Both mean rewriting the server's endpoints and store, not moving it.
- **One machine is enough by the averages, at 100,000 daily players too:** 500,000 fights a day are about 17 a second in the busy hour,
  under a tenth of what one core measured. The walls come in this order: **the midnight herd** (tickets come back at 00:00 UTC; if a
  tenth of the players fight in that minute, the queue passes the 10-second patience at **22,000-70,000** daily players), **the time
  to restore** a 220 GB file (about 45 minutes at 100,000), and, by extrapolation only, **the week's close** holding the write lock
  for about 10 s at around 500,000.
- **The law:** storing players' data on a host abroad is a transfer abroad. With no adequacy decision, it needs the Board's standard
  contract (controller to processor, "SS-2") signed in Turkish by the host, unchanged, and notified to the Authority within five
  working days. Explicit consent does not cover a server used every day. A server in Turkey avoids this for the storage, but not for
  anything else that goes abroad (an off-site backup, a proxy, a game backend service). The random player id, the hashed Play Games id
  and the save file are all personal data.

## 0. The machine on paper

What a machine needed that the repository did not have is now in `Server/deploy` (its README walks from an empty Ubuntu 24.04
machine to a running server): the release (`publish.sh`, framework-dependent and portable; SQLite's linux-x64 library ships in
it), the settings file, the systemd service (its own user, graceful stop, hardened, writes only its data folder), the proxy and its
certificate (Caddy, which renews by itself), the daily backup with a weekly restore into a scratch database, an update script that
goes back to the old release when the new one is not ready, the journal's limits, and the alarms (health, readiness, disk, the
database against its ceiling, failed jobs, the backup's age, the clock, the certificate). `DeployFilesTests` (9 tests) reads them
against the server: every setting is one it reads, ports and paths agree from file to file, the stop waits longer than the
server's own, every script the units call ships and parses. Nothing was run on Linux.

Still missing, each needing an account or a choice: a copy of the backups off the machine, a place for the alarms to go, a
domain name. And one finding:

- **The server targets .NET 9, whose support ended on 2026-11-10.** Microsoft's lifecycle page lists .NET 9 from 2024-11-12 to
  2026-11-10 ([lifecycle](https://learn.microsoft.com/lifecycle/products/microsoft-net-and-net-core), read 2026-12-24); the
  end was moved from May 2026 when standard-term releases got 24 months
  ([.NET blog, 2025-09-16](https://devblogs.microsoft.com/dotnet/dotnet-sts-releases-supported-for-24-months/)), and Microsoft
  recommends .NET 10, supported to November 2028 ([.NET blog, 2026-06-29](https://devblogs.microsoft.com/dotnet/dotnet-8-9-end-of-support/)).
  A server on the internet should not start on a runtime without security fixes: `Server/src` moves to net10.0 before a release
  (the client library, which Unity reads, is not affected). Not done here.

## 1. What the repository measured

| Measure | Value | Where |
|---|---|---|
| Fights a second, one writer | **600-730** on 12 cores (1 to 32 concurrent players) [M] | README, "Load (task 14)" |
| ...with the offer in the same run | 587 a second, P99 84 ms [M] | README, "Each endpoint on its own" |
| ...on 1 core / 2 cores | **221 / 332** a second at 32 callers, with the server's own writer thread [M] | README, same section |
| ...on a 14 GB database of 4.5 million fights | 530-569 a second, P95 22-24 ms [M] | README, "A database of 4.5 million fights" |
| Write lock held per fight | about 1.4 ms, of which 0.23 ms is the simulation (0.13) and the log's encoding (0.10) [M] | README, "Load" |
| CPU of one best-of-three | 0.30 ms of one core [M] | docs/55 section 10.7 |
| Reads and calls without the store | 6,600-76,000 a second [M] | README, "Each endpoint on its own" |
| Database per fight | 2.6 KB (70,000 fights); **3.1 KB** with indexes at 4.5 million (14,227 MB); 3.2 KB in the soak [M] | README; task 35's PR |
| WAL | about 4 MB; an online backup holds the checkpoint back and the WAL grows meanwhile [M] | README, "The disk" |
| Memory | working set **140-208 MB**, managed 22-41 MB, 2,000 players and a 256 MB database over 3 hours [M] | task 35's PR |
| Long holds of the write lock | week close 39 ms (about 2,000 players); retention 105-132 ms at the longest on 14 GB; deleting a player 7-30 ms [M] | README |
| Save backup | up to 512 KB a player, five revisions, 20 uploads a UTC day; the game's profile is about 1.5 KB | README; INTEGRATION.md 7; docs/73 (task 53 note) |
| Ceiling | `MaxDatabaseMb` 20,480: new accounts stop at 90 %, uploads at 100 % | README, "Limits" |
| Patience | a write waits up to 10 s (`StorePatienceMs`), then 503 `busy` | README, "The store" |

**Not measured** (README's own list): a network between client and server (TLS, distance), a slower disk such as a small VPS, more
than 2,000 players in a day's load, runs longer than a week. Linux: thread priorities are ignored there, "not measured". Every
estimate below inherits these gaps.

## 2. Sizing: from the measures to CPU, memory, disk, traffic and backups

**My usage model [E].** These are assumptions, not measures:
- Every daily player spends all **5 tickets**: README's own model ("10,000 players fighting five times a day"). An upper bound.
- About **20 server calls** a daily player a day: handshake, sign-in, account, tickets, an offer before each fight (5), one refresh,
  5 fights, league, claims, history, 2 save uploads.
- The busiest hour carries **12 %** of a day's calls (my guess for a mobile evening peak).
- About **100 KB on the wire** a daily player a day: a fight's answer about 2 KB (the compressed log is 0.9 KB, base64 on the wire,
  plus both builds), offers, a league table, two 16 KB saves (the README's endpoint test size), headers and TLS. That is about
  3 GB a month per 1,000 daily players.
- Accounts kept are about **10 times** the daily players: an account that fought lives 400 days after its last sign-in (README
  "Runbook", retention), and most installs stop playing. Each holds five 16 KB revisions and about 2 KB of other rows.

**The formulas.**
- Fights a day = 5 x daily players. Fights kept = 91 days of them (retention 90 days).
- Database = fights kept x 3.1 KB (= **1.41 MB a daily player**) + accounts x 82 KB (= **0.82 MB a daily player**) = about
  **2.2 MB a daily player**. With the real 1.5 KB profile instead of 16 KB, it would be about 1.5 MB.
- Disk = database + one local backup copy (`admin backup` writes a file before it goes off-site) + 10 GB for the system and logs.
- CPU per fight with everything (HTTP, JSON, SQL, commit) = 1 / 221 s = **about 4.5 ms of a core**, from the 1-core run. The
  simulation alone is 0.23-0.30 ms.
- Memory = the measured 140-208 MB process + the database's hot pages in the OS cache (today's offers, tickets, sessions, ratings,
  this week's league, recent fights: about 20 KB a daily player [E]).
- Backups = one consistent copy a day (`admin backup`, online, checked), **seven kept off-site**. Short, because a deleted account
  lives in older backups until they rotate (PRIVACY.md question 3).

| Daily players | Fights a day | Busy-hour fights/s | Busy-hour calls/s | Core-minutes a day for fights | Database | Disk | Memory | vCPU | Traffic a month | Seven backups |
|---|---|---|---|---|---|---|---|---|---|---|
| 100 | 500 | 0.02 | 0.1 | 0.04 | 0.2 GB | 10 GB | 0.5-1 GB | 1 | 0.3 GB | 2 GB |
| 1,000 | 5,000 | 0.17 | 0.7 | 0.4 | 2.2 GB | 15 GB | 1-2 GB | 1 | 3 GB | 15 GB |
| 10,000 | 50,000 | 1.7 | 6.7 | 3.8 | 22 GB | 55 GB | 2-4 GB | 1-2 | 30 GB | 155 GB |
| 100,000 | 500,000 | 17 | 67 | 37.5 | 220 GB | 450 GB | 8-16 GB | 4+ | 300 GB | 1.5 TB |

All [E] from [M]. The vCPU at 100,000 is for the herd and the jobs below, not for the averages. Note that the default
`MaxDatabaseMb` (20 GB) is reached at about 9,000 daily players: raise it with the disk.

## 3. Where one machine stops being enough

1. **Not the averages.** At 100,000 daily players the busy hour asks for about 17 fights a second: under 8 % of one core's 221. A
   small VPS's slower disk and Linux are not measured; even at a quarter of the speed it would be about a third of one core.
2. **The midnight herd comes first.** Tickets come back at 00:00 UTC. If a share *h* of the daily players fight in that minute, one
   writer drains them at 221-700 a second, and a write that waits more than 10 s answers 503 `busy` (the client backs off and
   retries). So the burst that fits is 2,200-7,000 fights: [E]
   - *h* = 10 %: trouble from **22,000-70,000** daily players;
   - *h* = 5 %: from 44,000-140,000;
   - *h* = 2 %: from 110,000-350,000.
   00:00 UTC is 03:00 in Turkey, so a Turkish audience bunches little. Task 35's soak saw 2,000 fights in one minute drained in 2-3 s
   with no error, though that herd was partly the harness's own bug (README decisions log, 42 (h)). The cure is a game rule (each
   player's own day, or a spread reset), as task 35 already said, not a bigger machine.
3. **Restore time.** One file on one disk means any host failure is an outage until a restore. At 100,000 daily players (220 GB), a
   download from off-site storage at 1 Gbit/s takes about 30 minutes and the copy about 20 more [E]. Whether that is acceptable is
   the owner's call; it is the second wall.
4. **The lock holds grow with the players.** Linear extrapolation only (the README calls the 10,000 figure "not measured"): the week's
   close at 39 ms for about 2,000 players would be about 0.2 s at 10,000, 2 s at 100,000 and **10 s at about 500,000**, where it meets
   the patience; deleting a player up to 1.5 s at 100,000. Retention already works in small adaptive batches.
5. **Disk.** At 100,000 daily players the database (about 220 GB) still fits one machine's local disk (Hetzner CPX62 has 640 GB).

**So:** one machine holds 100,000 daily players by these numbers, if the herd is spread and the ceiling raised. Past about 20,000,
check the herd in the real data first. Somewhere between a few hundred thousand players and the owner's tolerance for an hour's
restore, one machine stops being the right shape. That is a redesign (several writers or a managed database), not a bigger box.

## 4. The cost table

Every cell is the size chosen from section 2 and its monthly price, in the provider's currency, then USD and TL. Prices exclude VAT
or KDV unless said. Cells marked **[L]** are list prices; **[E]** cells add my usage model to list prices.

| Host | 100 daily players | 1,000 | 10,000 | 100,000 |
|---|---|---|---|---|
| **(a) Hetzner Cloud**, Nuremberg/Falkenstein, Germany. Machine + Hetzner's daily backups (+20 % [E]) | CPX02, 1 vCPU, 1 GB, 20 GB: **€7.79 = $8.32 = 428 TL** | CPX12, 1/2 GB/40 GB: **€14.39 = $15.37 = 791 TL** | CPX22, 2/4 GB/80 GB: **€23.99 = $25.63 = 1,320 TL** | CPX62, 16/32 GB/640 GB: **€156.59 = $167.29 = 8,614 TL** |
| Hetzner's cheaper CX line, shown but "currently unavailable" [L] | CX23, 2/4 GB/40 GB: €7.19 with backups | CX23: €7.19 | CX33, 4/8 GB/80 GB: €10.79 | none has 450 GB |
| **(a) DigitalOcean** droplet + daily backups (+30 %) [L] | 1/1 GB/25 GB: **$7.80 = 402 TL** | 1/2 GB/50 GB: **$15.60 = 803 TL** | 2/4 GB/80 GB: **$31.20 = 1,607 TL** | 8/16 GB/320 GB + 200 GB volume and its snapshots: **$156.80 = 8,074 TL** [E] |
| **(a) OVHcloud VPS**, "from" prices, weekly backup included [L] | VPS-1, 2/4 GB/40 GB: **$4.54 = 234 TL** | VPS-1: **$4.54** | VPS-2, 4/8 GB/75 GB: **$8.50 = 438 TL** | VPS-4, 8/24 GB/200 GB: **$23.37 = 1,203 TL**, about 250 GB of disk short (extra storage not priced) |
| **(a) Turhost VPS/VDS TR**, Istanbul, standard monthly price [L] | VPS TR 1, 1/1 GB/20 GB: **$16.68 = 859 TL** | VPS TR 2, 2/4 GB/40 GB: **$40.21 = 2,070 TL** | VDS TR 4, 4/8 GB/200 GB: **$72.79 = 3,748 TL** | VDS TR 12, 12/64 GB/1,000 GB: **$243.23 = 12,524 TL** |
| ...the same, campaign price (first 3 months or a 12-month term) [L] | $4.99 | $9.99 | $24.99 | $99.99 |
| **(a) Natro XCloud**, Turkey, list price (discounted price in brackets; KDV not stated) [L] | XCloud 1, 1/1 GB/20 GB: **370.23 TL = $7.19** (256.94) | XCloud 2, 2/4 GB/40 GB: **874.85 TL = $16.99** (514.40) | XCloud 4, 4/8 GB/300 GB: **2,574.08 TL = $49.99** (1,544.24) | XCloud 10, 10/64 GB/600 GB: **8,753.09 TL = $169.99** (4,376.29) |
| **(a) Radore** cloud server, location not stated [L] | CPU-Core, 2/2 GB/50 GB: **$8.50 = 438 TL** | CPU-Core: **$8.50** | Disk-Advance, 2/4 GB/200 GB: **$17.00 = 875 TL** | Disk-Infinity, 6/16 GB/500 GB: **$49.50 = 2,549 TL** (tight: 450 of 500 GB) |
| Off-site copy for any VPS: Hetzner Storage Box, Germany or Finland [L] | BX11, 1 TB: **€3.20 = $3.42 = 176 TL** | BX11 | BX11 | BX21, 5 TB: **€10.90 = $11.64 = 600 TL** |
| **(b) Fly.io**, Frankfurt: one Machine and a volume; SQLite works [E] | shared-cpu-1x 512 MB, 5 GB: **~$5.01 = 258 TL** | shared-cpu-1x 1 GB, 10 GB: **~$9.29 = 478 TL** | shared-cpu-2x 2 GB, 60 GB: **~$26.01 = 1,339 TL** (performance-1x: ~$48.63) | performance-2x 4 GB + 4 GB RAM, 450 GB: **~$194.14 = 9,996 TL** |
| **(b) Azure App Service (Linux) + Azure Database for PostgreSQL**, Germany West Central; SQLite not workable, the store must be ported [E] | B1 + B1ms + 32 GB: **~$32.06 = 1,651 TL** | the same: **~$32.06** | B2 + B2s + 64 GB: **~$93.19 = 4,798 TL** | P1v3 + B4ms + 512 GB + 200 GB egress: **~$449.91 = 23,167 TL** |
| **(c) Unity Gaming Services**: Cloud Code + Cloud Save; a rewrite [E] | **$0** | **~$1.22 = 63 TL** | **~$69.11 = 3,559 TL** | **~$772.91 = 39,799 TL** |
| **(c) PlayFab** pay-as-you-go, or Standard ($99 a month) where cheaper; Azure Functions bill not included; a rewrite [E] | free in development mode (up to 1,000 lifetime players), then **~$1.95** | **~$19.46 = 1,002 TL** | Standard: **~$116.80 = 6,014 TL** | Standard: **~$1,632.80 = 84,076 TL** |

**How each row was priced.**
- **Hetzner** [L], read twice on 2026-12-24 (a second, independent read confirmed every Germany price below). Both pages' text also
  carries "This product is currently unavailable. Please check back later." beside every plan, the CPX plans too: whether new
  machines can be ordered now, or the line is the page's hidden template, could not be told from the text.
  [regular performance](https://www.hetzner.com/cloud/regular-performance) and
  [cost-optimized](https://www.hetzner.com/cloud/cost-optimized), read 2026-12-24. Germany: CPX02 €6.49, CPX12 €11.99, CPX22 €19.99,
  CPX32 €35.99, CPX42 €69.99, CPX52 €100.99, CPX62 €130.49. Helsinki is about 15 % cheaper (CPX22 €16.99). 20 TB of traffic is
  included in the EU, which covers every tier here, and the IPv4 address is included. The whole CX/CAX line (CX23 €5.99, CAX11 €6.49,
  CX33 €8.99, CX43 €16.49, CX53 €29.99) reads "This product is currently unavailable". Backups: the page says "from €1.0980", which
  is 20 % of the €5.49 plan. The 20 % is my reading. [Storage Box](https://www.hetzner.com/storage/storage-box/): BX11 1 TB €3.20,
  BX21 5 TB €10.90.
- **DigitalOcean** [L], [droplets](https://www.digitalocean.com/pricing/droplets) and [volumes](https://www.digitalocean.com/pricing/volumes),
  read 2026-12-24. $6/$12/$24/$96 droplets. Daily backups are 30 % of the droplet (weekly 20 %). Volumes are $0.10/GiB and their
  snapshots $0.06/GiB. 1-6 TB of transfer is included.
- **OVHcloud** [L], [VPS](https://www.ovhcloud.com/en/vps/), read 2026-12-24. "From" $4.54/$8.50/$12.32/$23.37 with unlimited
  traffic and a weekly backup included. The page excerpt named no locations or commitment.
- **Turhost** [L], [VPS TR](https://www.turhost.com/sunucu/vps-tr-sunucu/), read 2026-12-24. Istanbul, Türk Telekom Gayrettepe;
  "aylık KDV hariç fiyatlardır". Daily backups are kept 30 days at no stated price, and the terms make the customer responsible for
  their own backups.
- **Natro** [L], [XCloud](https://www.natro.com/sunucu-kiralama/vps-tr-sunucu), read 2026-12-24. "Türkiye lokasyonlu", city not
  named. A New Year 2027 campaign shows 31-55 % off. Whether the TL prices include KDV is not stated.
- **Radore** [L], [cloud server](https://www.radore.com/tr/hizmetler/bulut-sunucu), read 2026-12-24. "Fiyatlara KDV dahil değildir."
  No location and no traffic allowance on the page.
- **Fly.io** [L], [pricing](https://docs.fly.io/about/pricing), read 2026-12-24, for Ashburn: shared-cpu-1x 512 MB $3.69, 1 GB
  $6.70; shared-cpu-2x 2 GB $13.39; performance-1x 2 GB $33; performance-2x 4 GB $66; extra RAM $6/GB. Volumes $0.15/GB,
  snapshots $0.08/GB past 10 GB free, egress $0.02/GB in Europe, a dedicated IPv4 $2 (a shared one free). Frankfurt's regional table
  did not render. Its one example (shared-cpu-1x 1 GB $7.73 against $6.70) gives the x1.15 I applied to compute [E]. A 12-month
  regional reservation is 30 % off compute.
- **Azure** [L], from the public [Retail Prices API](https://prices.azure.com/api/retail/prices) (`germanywestcentral`, read
  2026-12-24); the [App Service Linux page](https://azure.microsoft.com/en-us/pricing/details/app-service/linux/) showed "$-"
  placeholders. App Service Linux B1 $0.01802/h ($13.15), B2 $26.31, P0v3 $64.97, P1v3 $129.94. PostgreSQL Flexible B1ms $14.53,
  B2s $58.11, B4ms $232.43; storage $0.137/GB, backup storage $0.103/GB. Internet egress: first 100 GB free, then $0.087/GB. The
  32 GB smallest database disk and the free backup allowance are from memory, not read.
- **Unity Gaming Services** [L], [pricing](https://unity.com/products/gaming-services/pricing), read 2026-12-24. Cloud Code: 1 M
  calls, 20 compute hours and 1 GiB egress free, then $1.50 per million, $0.00002 a compute second, $0.25/GiB. Cloud Save: 5 GiB, 1 M
  writes and 1 M reads free, then $0.50/GiB, $0.025 per 10,000 writes, $0.009 per 10,000 reads. Authentication free; Leaderboards
  "Free, subject to fair use". My model [E] for each daily player a day: 20 Cloud Code calls of 0.1 s each (docs/55's assumption),
  30 writes, 60 reads, 100 KB out, 2.2 MB stored. Check: the same model at 2,000 daily players (about docs/55's "10k MAU") gives
  $6.85, close to docs/55's "~$5".
- **PlayFab** [L], [pricing](https://developer.microsoft.com/en-us/games/products/playfab/pricing), read 2026-12-24.
  Pay-as-you-go: profile writes $7.15/M, reads $0.33/M, profile storage $1.54/GB, CloudScript $0.22 per million executions and
  $0.022 per 1,000 GB-s. Standard: $99 with 30 M writes, 60 M reads, 10 GB, 1 M executions and 400k GB-s included. Development
  mode: "Up to 1,000 lifetime players per title". Writes are metered in 1 KB blocks, so I counted 70 blocks a daily player a day,
  of which a 16 KB save upload is 16 [E]. Sources disagree on whether a block is counted per key or per request.

**What the table leaves out.** A domain name and TLS certificates (Let's Encrypt behind a reverse proxy costs nothing). The owner's
time: patches, backups that are checked, the 3 a.m. outage (docs/55 4.2 put it at "+10-15 days to build and a standing monthly cost
in time"). For (b)-Azure and (c), the days to port the store or rewrite the server.

**Managed platforms and SQLite, in plain words.**
- **Fly.io: supported, with the VPS's limits.** "A Fly Volume is a slice of an NVMe drive on the same physical server as the
  Machine"; "A volume can attach to one Machine"; "Volumes don't have built-in replication"; daily snapshots are kept 5 days by
  default and "shouldn't be your primary backup method" ([volumes overview](https://docs.fly.io/volumes/overview/), read 2026-12-24).
  So it is one machine with one disk, as on a VPS: the same off-site backup is needed, and a deploy restarts the one machine.
- **Azure App Service: not workable for this store.** Microsoft: "The `%HOME%` directory in an app maps to a content share in Azure
  Storage", and "The only persistent writeable storage that an app can depend on is the per-app content directory structure stored on
  the App Service UNC shares". The local disk is "*not* persistent across app restarts"
  ([operating system functionality](https://learn.microsoft.com/en-us/azure/app-service/operating-system-functionality), updated
  2026-11-25, read 2026-12-24). SQLite: "WAL does not work over a network filesystem" ([wal.html](https://www.sqlite.org/wal.html),
  read 2026-12-24). The server runs WAL, so on App Service it needs a managed database. `IStore` keeps all the SQL in one class
  (`SqliteStore`), so a port is bounded, but it is not free: the `IMMEDIATE` single-writer design, migrations and the kill tests are
  SQLite's.
- **A game backend service** stores data its own way (Cloud Save documents, PlayFab profiles). The server's transactions (a ticket and
  a fight in one write, idempotency keys, the week's close) would have to be rebuilt on those stores. docs/55 4.2 expected the C#
  arena core to run in a Cloud Code module; that was not re-checked here.

## 5. Which to pick, by this page's numbers only

- **Up to 10,000 daily players:** one Hetzner machine in Germany (€8-24) with a Storage Box (€3.20). It is the least money, but it is a
  transfer abroad (section 6). With the data in Turkey: Natro or Radore at about the same money, or Turhost at its standard prices,
  with the off-site copy also inside Turkey (not priced here).
- **At 100,000:** still one machine (Hetzner CPX62 about €157, Turhost VDS TR 12 about $243), after the herd is spread. Fly.io is the
  managed option that keeps the code as it is (about $194). UGS and PlayFab are four to ten times the VPS.

## 6. Turkish law on where the data lies (not legal advice)

### 6.1 The texts read

- **Law 6698** (KVKK), consolidated text on [mevzuat.gov.tr](https://www.mevzuat.gov.tr/MevzuatMetin/1.5.6698.pdf), read 2026-12-24.
  Resmî Gazete 7/4/2016, no. 29677. Article 9 was replaced by **Law 7499** of 2/3/2024 (its article 34), published in the
  [Resmî Gazete of 12/3/2024, no. 32487](https://www.resmigazete.gov.tr/eskiler/2024/03/20240312-1.htm), in force **1/6/2024**. Under
  temporary article 3, the old 9(1) ran beside it until 1/9/2024.
- **The Regulation on transfers abroad** ("Kişisel Verilerin Yurt Dışına Aktarılmasına İlişkin Usul ve Esaslar Hakkında Yönetmelik"),
  [Resmî Gazete 10/7/2024, no. 32598](https://www.resmigazete.gov.tr/eskiler/2024/07/20240710-2.htm), read 2026-12-24.
- The Authority (kvkk.gov.tr), read 2026-12-24:
  - [Standart Sözleşmeler](https://www.kvkk.gov.tr/Icerik/7929/Standart-Sozlesmeler): the four contracts;
  - the notice of [25 October 2024](https://www.kvkk.gov.tr/Icerik/8043/Standart-Sozlesme-Bildirim-Modulu-Hakkinda-Kamuoyu-Duyurusu)
    (the online notification module);
  - the notice of [5 February 2025](https://www.kvkk.gov.tr/Icerik/8170/Yurt-Disina-Kisisel-Veri-Aktariminda-Kullanilacak-Standart-Sozlesmelerde-Dikkat-Edilmesi-Gereken-Hususlara-Iliskin-Kamuoyu-Duyurusu)
    (what to watch in standard contracts);
  - the [transfer guide of 2 January 2025](https://www.kvkk.gov.tr/Icerik/8143/Kisisel-Verilerin-Yurt-Disina-Aktarilmasi-Rehberi);
  - Board decision [2022/249 of 17/03/2022](https://www.kvkk.gov.tr/Icerik/7558/2022-249);
  - the notices on [fines (31 December 2025)](https://www.kvkk.gov.tr/Icerik/8145/6698-sayili-kisisel-verilerin-korunmasi-kanunu-kapsaminda-idari-para-cezasi-tutarlari)
    and [VERBIS (1 October 2025)](https://kvkk.gov.tr/Icerik/8388/KAMUOYU-DUYURUSU).

### 6.2 Are these personal data?

Article 3(1)(d): personal data is "Kimliği belirli veya belirlenebilir gerçek kişiye ilişkin her türlü bilgi" (any information on an
identified or identifiable natural person). Article 3(1)(b) sets the bar for anonymous: data that cannot be linked to a person
"başka verilerle eşleştirilerek dahi hiçbir surette" (in no way, even by matching with other data). By that bar:

- **The random player id** (`p` + 32 hex): **personal data**, pseudonymous. It singles out one person's account. The phone that holds
  it, a Play Games link and the support procedure (README, "A player asks for deletion") can all tie it to a person. PRIVACY.md
  section 2 already says so.
- **The hashed Play Games id** (SHA-256, no secret key): **personal data**. The server receives the clear id from Google at every
  Play Games sign-in and matches it by hashing it again. A hash that can be recomputed from an id that exists elsewhere links by
  "matching with other data", so it is not anonymisation. The KVKK guides I found do not name hashing; this reading is mine.
- **The save file**: **personal data**, because it is stored under the player id and restorable to that player. Its contents are game
  progress with no personal fields (PRIVACY.md) and nothing of the special categories of Article 6.
- Also: **IP addresses.** The server keeps them in memory only (rate limits). A reverse proxy in front of it logs them by default,
  so that proxy's logs need the same care.

The controller is the developer (a natural person can be one: Article 3(1)(ı) "gerçek veya tüzel kişi"); the host is the processor.

### 6.3 A server outside Turkey, for example in Germany

1. **It is a transfer.** Board decision 2022/249 found that keeping users' data in data centres abroad is a transfer: "veri
   merkezlerinde tutulmasının yurt dışına aktarım niteliğinde olduğuna". The Authority's 2025 guide names "bir hizmet sağlayıcı
   tarafından sunulan yurt dışında bulunan bir bulutta depolama" (storage in a provider's cloud abroad) as a transfer. Its example 4:
   a controller in Turkey sending data to its processor abroad is a transfer.
2. **The route.** Article 9(1) allows a transfer to a country with an adequacy decision. I found none for Germany or any country; the
   2025 guide still says "henüz Kurul tarafından belirlenmemiştir" (not yet determined by the Board) about the old list. Without
   one, Article 9(4) needs a legal ground of Articles 5-6, that the players can "haklarını kullanma ve etkili kanun yollarına
   başvurma" (use their rights and seek effective remedies) in that country, and one of four safeguards. For a small developer the
   only practical one is **(c) the Board's standard contract**.
3. **Which contract:** **SS-2, "Veri Sorumlusundan Veri İşleyene"** (controller to processor), one of the four on the Authority's
   page. The developer is the exporter, the host (Hetzner, DigitalOcean, Fly.io...) the importer.
4. **How:**
   - The contract must be used "herhangi bir değişiklik yapılmaksızın" (without any change; Regulation art. 14(3)); only optional or
     alternative clauses may be chosen (notice of 5 Feb 2025).
   - Both parties must sign the **Turkish** text and write their signature dates on it (same notice).
   - It is notified to the Authority **within five working days**. Law art. 9(5): "imzalanmasından itibaren beş iş günü içinde"
     (from signing). Regulation art. 14(5): "imzaların tamamlanmasından itibaren" (from when the signatures are complete). The
     notice goes physically, by KEP, or through the online module (standartsozlesme.kvkk.gov.tr, notice of 25 Oct 2024). If the
     contract does not say who notifies, the exporter does (Regulation art. 14(5)).
   - Onward transfers and sub-processors (a host's own backup site, an off-site Storage Box in another country) are covered by SS-2's
     sections on them and by Law art. 9(8).
5. **Consent does not replace it.** The exceptions of Article 9(6), explicit consent among them, apply only "arızi olmak kaydıyla"
   (if occasional). The guide: "Olağan faaliyet akışı içindeki aktarımlar istisnai aktarıma konu edilemez" (transfers in the ordinary
   course of activity cannot use the exceptions). A server used every day is the ordinary course.
6. **The fine for not notifying:** Article 18(1)(d), added by Law 7499: 50,000 to 1,000,000 TL in the 2024 text. The amounts are
   raised every year; the Authority's notice of 31 Dec 2025 links a 2026 table I could not read. A law firm gives 90,308-1,806,177 TL
   for 2026 (secondary, not verified).
7. **The privacy notice** must say to whom and why data is transferred: Article 10(1)(c), "kimlere ve hangi amaçla aktarılabileceği".
8. **The practical catch:** the host has to sign the Turkish SS-2, unchanged. A GDPR data-processing agreement or the EU's standard
   clauses are not it. Whether Hetzner, DigitalOcean, OVH, Fly.io, Microsoft or Unity will sign it was **not verified**. If the
   chosen host will not, a server abroad has no lawful route for daily use.

### 6.4 A server in Turkey

- Storing on a Turkish host (Turhost's Istanbul data centre; Natro XCloud "Türkiye lokasyonlu"; Radore's location was not stated) is
  not a transfer abroad. Article 12 (security) and the processor's joint responsibility (12(2)) still apply.
- Anything that leaves Turkey is a transfer again: an off-site backup abroad (a Hetzner Storage Box), a CDN or proxy abroad in front
  of the server, a game backend service, possibly the Play Games sign-in itself (the server sends Google a code to learn the player's
  id; whether that is a transfer by the developer is a question for the lawyer). The guide also counts remote access from abroad,
  even "yalnızca ... bir ekranda görüntülenmesi" (only viewing on a screen), as a transfer.

### 6.5 What applies wherever the server is

- **VERBIS.** Law art. 16 lets the Board exempt controllers. The Board's notice of 1 Oct 2025 recounts the criteria for controllers
  whose main activity is not special-category data: fewer than 50 employees a year and a balance sheet under 100 million TL (2018/87,
  as amended by 2023/1154). A solo developer looks exempt. How a person who keeps no balance sheet counts (a decision 2025/2393) I saw
  only in secondary sources. The exemption removes none of the other duties.
- **Breach:** Article 12(5), "en kısa sürede" to the person and the Board; the Board's 72-hour rule (decision 2019/10) was not re-read.
- **Requests:** answered within 30 days (Article 13; PRIVACY.md question 12 already uses it).

### 6.6 E-commerce, İYS, BTK: only where they touch the server

- **İYS / Law 6563.** It governs "ticari elektronik ileti" (telephone, e-mail, SMS and similar, sent for commercial purposes; art. 2),
  which need prior consent (art. 6) ([text](https://www.mevzuat.gov.tr/MevzuatMetin/1.5.6563.pdf), read 2026-12-24). The server sends no
  messages and holds no address to send to. **Does not apply** to it. It would if marketing e-mail or SMS were ever added (push
  notifications not checked).
- **Law 5651** ([text](https://www.mevzuat.gov.tr/MevzuatMetin/1.5.5651.pdf), read 2026-12-24):
  - The developer is the "içerik sağlayıcı" (content provider) of what the game serves (art. 2(f), 4). The traffic-log duty of a
    "yer sağlayıcı" (art. 5(3): one to two years) falls on whoever operates "hizmet ve içerikleri barındıran sistemleri"; that is
    the host. The game takes no free text from players.
  - **New in 2026:** Law 7578 of 22/4/2026 added "oyun", "oyun geliştirici" and "oyun platformu" to art. 2, and an additional
    article 5. A game platform may offer only rated games; it must give parental controls over account settings and paid
    transactions; a foreign platform with more than 100,000 daily users from Turkey needs a representative. Fines run from 1 to
    30 million TL.
  - Law 7590 of 24/7/2026 made "Başkanlık" in 5651 the **Siber Güvenlik Başkanlığı**, so the body under 5651 is no longer BTK by
    that text.
  - Whether a single game's own arena server is an "oyun platformu" (the definition includes infrastructure that coordinates
    "kullanıcılar arası etkileşim", interaction between users) and whether the rating regulation has been issued were **not
    verified**. Either way it does not depend on where the server stands.
- **Outside Turkish law, one line:** a server in Germany does not by itself bring the GDPR. Offering the game to people in the EU
  does (GDPR art. 3(2)). Not researched further.

## 7. What could not be verified

**Load and sizing**
- The usage model of section 2 (calls, bytes, peak share, the real size of an uploaded save, 10 accounts per daily player) is mine.
  The repository measured none of it for real players.
- Performance on a small VPS, on Linux, behind TLS and over a real network: the README lists these as not measured. So are memory
  above 2,000 players and lock holds above 10,000 players (extrapolated linearly here).

**Hosts**
- Hetzner:
  - the backup price as a percentage (20 % is my reading of "from €1.0980");
  - the price of a Cloud Volume (not on its pages; a third party gives €0.0572/GB after the 2026 increases);
  - when the CX/CAX line returns;
  - whether German VAT is charged to a customer in Turkey, and whether Turkish KDV applies by reverse charge to foreign hosting.
- OVH: locations, commitment behind "from", the daily-backup price, extra storage.
- DigitalOcean: that the price is the same in Frankfurt (the page lists one price); the bandwidth overage price.
- Turkish hosts: Natro's city and KDV; Radore's location and traffic; Turhost's backup price; how long the campaign prices last.
- Fly.io: Frankfurt's own prices (one example only); whether any free allowance applies to a new organisation.
- Azure: the list page showed placeholders, so the prices come from the Retail Prices API. PostgreSQL's smallest disk and free
  backup storage are from memory. Microsoft was not asked about SQLite; the conclusion rests on its storage page and SQLite's WAL
  page.
- UGS: Cloud Save's item size limits, whether compute seconds are wall-clock, where the data is stored, whether the arena core runs in
  Cloud Code unchanged.
- PlayFab: whether writes are counted per key or per request; the Azure Functions bill for CloudScript.
- The exchange rate is the 23.12.2026 bulletin, which is what `today.xml` served on the 24th.

**Law**
- Whether any adequacy decision has been issued by 2026-12-24 (none found).
- Whether any foreign host named here signs the Turkish SS-2 unchanged.
- The 2026 fine amounts (the Authority's PDF table was not read).
- The VERBIS rule for a controller with no balance sheet (2025/2393, secondary sources only).
- Whether the Play Games code exchange with Google is a transfer by the developer.
- Whether the arena server is an "oyun platformu" under Law 5651's new additional article 5, and whether its regulation exists.
- Push notifications under Law 6563.
- The GDPR's reach for EU players.

## Özet

- Boş bir Linux makinesinden çalışan sunucuya gereken dosyalar yazıldı (servis, vekil ve sertifika, günlük yedek ve haftalık geri yükleme denemesi, güncelleme, günlük sınırı, alarmlar); bir test hepsini sunucuya karşı okuyor. Linux'ta çalıştırılmadı.
- Sunucu .NET 9 hedefliyor; desteği 10 Kasım 2026'da bitti. Yayından önce .NET 10'a geçmeli.
- Maliyet: 10.000 günlük oyuncuya kadar tek Hetzner makinesi ayda yaklaşık 8-24 €, 100.000'de yaklaşık 157 €; Türkiye'deki sunucular 1-3 kat.
- Unity Gaming Services ve PlayFab küçükte en ucuz, 100.000'de en pahalı (770-1.600 $) ve sunucunun yeniden yazılmasını ister.
- Tek makine ortalamaya 100.000'de de yetiyor; ilk duvar gece yarısı bilet yenilenmesindeki yığılma.
- Hukuk (avukat görüşü değil): yurt dışındaki sunucu yurt dışına aktarımdır; sağlayıcı Türkçe standart sözleşmeyi (SS-2) değiştirmeden imzalamalı ve 5 iş günü içinde Kurum'a bildirilmeli. Açık rıza günlük kullanımı karşılamaz.
- Oyuncu kimliği, Play Games kimliğinin özeti ve kayıt dosyası kişisel veridir.
- Doğrulanamayanlar: yabancı bir sağlayıcının SS-2'yi imzalayıp imzalamayacağı, 2026 ceza tutarları, kullanım modeli.
