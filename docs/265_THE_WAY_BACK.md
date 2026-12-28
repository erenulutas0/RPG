# The way back: from an empty folder to a running server by one command

LIST-8 task 141, 2026-12-28. The machine is gone, or its database is. What is left is the repository and yesterday's backup.

    sudo bash Server/deploy/arena-back.sh <release or checkout> <backup, or the folder that holds them>
    bash Server/deploy/arena-back.sh . ~/backups --here ~/trial --port 5181        # on any computer, as practice

## What it does

1. **Says at once everything that is missing** (the ASP.NET Core 10 runtime, `curl`, the SDK and git when it is given a checkout, root, systemd, a taken port, room on the disk for three copies), before it touches anything. It fetches nothing itself; building from a checkout takes two packages from this computer's cache, or from the network when they are not there.
2. **The release.** From a checkout it runs `publish.sh`; a tarball it unpacks; a folder already unpacked is brought to `/opt/cryptforge/releases` first (the service's user sees neither root's home nor `/tmp`).
3. **The machine's own** (not with `--here`): the user, the folders, the settings, the units, the journal's limits. What is there stays, and is named when the release has another: a second run on a living machine changes no `arena.env` and no unit. **Its database and its port are where that `arena.env` says.**
4. **The newest backup that is whole.** Newest by the time in its name, since a copied file has lost its own. A torn one is named and the one before it taken; a release too old for the newest backup is said, and no older backup is taken for it. An existing database is kept beside the new one (`admin restore` does that).
5. **The start and the proof:** once the old service is stopped nothing may answer on its port; then the start, `/readyz`, the players and fights it holds. If it does not answer, the commands that bring back the release and the database from before are printed.

If anything fails before the new database is in place, what ran before is started again on its own database: the server, the watch and the daily backup, each if it ran.

## Done here

On this Windows computer, 127.0.0.1 only, while three measurements ran beside it; the backup made by `admin backup` from a database of 3,000 players and 16,000 fights (49 MB). In
the backups' folder lay a newer file cut off in the middle, on purpose.

| | seconds |
|---|---|
| the repository into an empty folder (a local clone, only the server's folders) | 6 |
| the release built from it | 42 |
| the torn backup refused, the one before it put back | 6 |
| the server answers `/readyz` | 4 |
| **from the empty folder to the players** | **61** |
| again with the release already built | 12 |

A larger database takes longer: the restore copies and checks the whole file, `arena-update.sh` reckons with 40 MB a second. A clone over the network and a backup fetched from elsewhere come on top.

## What was not done

- **The part for a real machine has not run on one.** `ArenaBackTests` (15) runs its own words in bash with a folder for `/` and made-up `systemctl`, `useradd` and `dotnet`: the order (stop, restore,
  start), what is kept, what happens when no backup is whole or a step in the middle fails. Owners, modes and systemd itself are only on paper.
- The domain name, Caddy's certificate, the firewall and the addresses of the alarms stay by hand (`Server/deploy/README.md` steps 1, 2 and 8); the command says so at its end.
- Accounts deleted between the backup and the loss come back with the backup. With the old database still there, `admin restore` names their number and `--delete-again` removes them; with it gone,
  nobody can know which they were.

## Two finds on the way

- The line that stops the trial stopped only the shell around the server; the server went on. Mended: the number kept is now the server's own.
- `publish.sh` packed the scripts but not the settings and the units, so a release alone could not set a machine up. They now lie in the release under `machine/`.

## What a second reader found

The first version of the command was put before a reader who was given the code and no opinion of it. Eight of the finds stood, each now with its test:

| It would have | How |
|---|---|
| **taken an older backup for the newest, and said "done"** | the copy before an update is named after a commit; four digits at its end were read as the year (67 of the last 400 commits end so) |
| **said "it answers" of another process** | a trial left running on the service's port answers, while the service itself dies on the taken port |
| **put the players into a database nobody reads** | the path was fixed, though a kept `arena.env` may name another |
| **gone back days without need** | a release older than the newest backup refuses it; the next older one was taken |
| filled the disk half way | no look at the room before three copies are made |
| left the operator without a way back | a new release that does not start: the old one's place was not even named |
| given no reason for a failed build | the compiler's words were swallowed |
| left alarms and backups off after a failure | the timers came back only when the server had been running |

## Özet

- Makine ya da veritabanı giderse tek komut yetiyor: `arena-back.sh`. Elde olması gereken: depo (ya da hazır paket) ve dünkü yedek.
- Burada boş bir klasörden denendi: 61 saniyede 3.000 oyunculu sunucu ayakta. En yeni yedek bilerek bozuktu; komut onu söyledi ve bir öncekini aldı.
- Eksik ne varsa baştan hepsini birden söylüyor, eski ayarları ve eski veritabanını silmiyor.
- İkinci bir okuyucu ilk hâlinde sekiz hata buldu; en kötüsü: bazı yedek adlarında eski yedeği en yeni sanıp "tamam" diyordu. Hepsi düzeltildi, her birinin testi var.
- Gerçek bir Linux makinesinde denenmedi: kiralık makine yok. O kısım yalnız taklit bir makinede sınandı.
- Alan adı, sertifika ve güvenlik duvarı elle kalıyor; komut sonunda hatırlatıyor.
- Öneri: makine kiralanınca ilk iş bu komutu orada bir kez çalıştırmak, sonra ayda bir `--here` ile denemek.
