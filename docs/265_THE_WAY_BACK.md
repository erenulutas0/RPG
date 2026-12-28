# The way back: from an empty folder to a running server by one command

LIST-8 task 141, 2026-12-28. The machine is gone, or its database is. What is left is the repository and yesterday's backup.

    sudo bash Server/deploy/arena-back.sh <release or checkout> <backup, or the folder that holds them>
    bash Server/deploy/arena-back.sh . ~/backups --here ~/trial --port 5181        # on any computer, as practice

## What it does

1. **Says at once everything that is missing** (the ASP.NET Core 10 runtime, `curl`, the SDK when it is given a checkout, root, systemd, a taken port), before it touches anything. It downloads nothing.
2. **The release.** From a checkout it runs `publish.sh`; a tarball it unpacks; a folder already unpacked it takes as it is.
3. **The machine's own** (not with `--here`): the user, the folders, the settings, the units, the journal's limits. A setting that is there stays: a second run on a living machine changes no `arena.env`.
4. **The newest backup that is whole.** Newest by the day in its name, since a copied file has lost its own time. A torn one is named and the one before it taken. An existing database is kept beside the new one (`admin restore` does that).
5. **The start and the proof:** `/readyz`, then the players and fights it holds.

If anything fails before the new database is in place, a server that ran before is started again on its own database.

## Done here

On this Windows computer, 127.0.0.1 only, while three measurements ran beside it; the backup made by `admin backup` from a database of 3,000 players and 16,000 fights (49 MB). In
the backups' folder lay a newer file cut off in the middle, on purpose.

| | seconds |
|---|---|
| the repository into an empty folder (a local clone, only the server's folders) | TIMECLONE |
| the release built from it | TIMEBUILD |
| the torn backup refused, the one before it put back | TIMEBACK |
| the server answers `/readyz` | TIMEREADY |
| **from the empty folder to the players** | **TIMEALL** |
| again with the release already built | 12 |

A larger database takes longer: the restore copies and checks the whole file, docs/85's runs read about 40 MB a second. A clone over the network and a backup fetched from elsewhere come on top.

## What was not done

- **The part for a real machine has not run on one.** `ArenaBackTests` (6) runs its own words in bash with a folder for `/` and made-up `systemctl`, `useradd` and `dotnet`: the order (stop, restore,
  start), what is kept, what happens when no backup is whole or a step in the middle fails. Owners, modes and systemd itself are only on paper.
- The domain name, Caddy's certificate, the firewall and the addresses of the alarms stay by hand (`Server/deploy/README.md` steps 1, 2 and 8); the command says so at its end.
- Accounts deleted between the backup and the loss come back with the backup. With the old database still there, `admin restore` names their number and `--delete-again` removes them; with it gone,
  nobody can know which they were.

## Two finds on the way

- The line that stops the trial stopped only the shell around the server; the server went on. Mended: the number kept is now the server's own.
- `publish.sh` packed the scripts but not the settings and the units, so a release alone could not set a machine up. They now lie in the release under `machine/`.

## Özet

- Makine ya da veritabanı giderse tek komut yetiyor: `arena-back.sh`. Elde olması gereken: depo (ya da hazır paket) ve dünkü yedek.
- Burada boş bir klasörden denendi: TIMEALLTR saniyede 3.000 oyunculu sunucu ayakta. En yeni yedek bilerek bozuktu; komut onu söyledi ve bir öncekini aldı.
- Eksik ne varsa baştan hepsini birden söylüyor, hiçbir şey indirmiyor, eski ayarları ve eski veritabanını silmiyor.
- Gerçek bir Linux makinesinde denenmedi: kiralık makine yok. O kısım yalnız taklit bir makinede sınandı.
- Alan adı, sertifika ve güvenlik duvarı elle kalıyor; komut sonunda hatırlatıyor.
- Öneri: makine kiralanınca ilk iş bu komutu orada bir kez çalıştırmak, sonra ayda bir `--here` ile denemek.
