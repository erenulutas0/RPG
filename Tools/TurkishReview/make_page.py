"""One page of every Turkish text that still waits for the owner's yes (docs/83, docs/73 task 66).

    python -B Tools/TurkishReview/make_page.py OUT.html [PICTURES]

Reads the drafts from Strings.txt, so it is made again after any change: a row is a draft when its note or its section's
header says so. PICTURES is a folder like ArtDirection/2026-12-22; a missing picture is left out. The page needs no network:
the pictures are inside it, the answers stay in the browser, and one button copies them as text.
"""
import base64
import html
import io
import json
import os
import re
import sys

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
TABLE = os.path.join(ROOT, "Assets", "_Project", "Resources", "Localisation", "Strings.txt")

# id, title, where the player sees it, picture, question with its recommendation, what a key must start with
GROUPS = [
    ("resume", "Yarım kalan sefere devam", "Oyun sefer ortasında kapandıysa, açılışta çıkan ekran.",
     "resume-offer-built/00-overview-1080x1920.png",
     ["“Seferin saklandı” mı, “Seferin kaydedildi” mi? Önerim: “kaydedildi”. Oyunun başka yerlerinde de “kayıt” diyoruz, "
      "“saklandı” gizlendi gibi de okunuyor."], ("resume.",)),
    ("first", "Yeni oyuncunun ilk seferi", "İlk kez oynayana küçük ipuçları: yürüme, yetenek, dayanıklılık, risk.",
     "first-run-built/03-butun-satirlar.png",
     ["“Riskte: …” durak ekranında da kalsın mı? Önerim: evet, oyuncu bu kelimeyi duraklatma ekranından tanıyor."],
     ("first_run.", "ability_")),
    ("settings", "Duraklatma ekranı ve Ayarlar sayfası", "Ses düğmeleri, gizlilik bağlantısı, lisanslar ve verileri silme sorusu.",
     "settings-built/05-silme-sorusu-tr-1080x1920.png",
     ["“Verilerimi sil” mi, “Her şeyi sıfırla” mı? Önerim: “Verilerimi sil”; Google Play de bu sözü kullanıyor."],
     ("settings.",)),
    ("death", "Sefer sonu: ölüm sebebi", "Sonuç ekranında “seni ne düşürdü” satırı, 4. ve 5. katın tehlikeleri.", None, [],
     ("prototype.",)),
    ("role", "Arena: rol etiketleri", "Arenada kahraman kartının üstündeki tek kelime.", "arena-b-built/05_kartlar_yakin.png", [],
     ("arena.role.", "arena.reach.")),
    ("skill", "Arena: yetenek adları", "Dövüşte yetenek kullanılınca çıkan ad.", None, [], ("arena.skill.",)),
    ("why", "Arena: dövüş özeti", "Dövüş bitince “ne kadarını ne yaptı” satırları.", None,
     ["Tess'in kıvılcımı için “Arklar” mı, “Sıçramalar” mı? Önerim: “Sıçramalar”; yeteneğin açıklaması da bu kelimeyi kullanıyor."],
     ("arena.why.",)),
    ("achui", "Başarımlar: ekran yazıları", "Bildirim, sonuç kartı ve başarımlar sayfası.",
     "achievements-built/03-sayfa-vanguard-tr-1080x1920.png",
     ["“Bu sefer kazanıldı”, “bu kez kazanıldı” diye de anlaşılıyor. Önerim: “Bu seferde kazanıldı”."],
     ("achievement.", "achievements.", "result.achievements")),
    ("ach_general", "Başarımlar: herkes için", "Her kahramanın kazanabildikleri.", "achievements-built/04-sayfa-genel-tr-1080x1920.png",
     [], None),
    ("ach_vanguard", "Başarımlar: Vanguard", "", None, [], ("ach_vanguard_",)),
    ("ach_ilya", "Başarımlar: Ilya", "", None, [], ("ach_ilya_",)),
    ("ach_nix", "Başarımlar: Nix", "", None, [], ("ach_nix_",)),
    ("ach_orr", "Başarımlar: Orr", "", None, [], ("ach_orr_",)),
    ("ach_tess", "Başarımlar: Tess", "", None, [], ("ach_tess_",)),
    ("ach_sable", "Başarımlar: Sable", "", None, [], ("ach_sable_",)),
    ("other", "Diğer", "", None, [], ("",)),
]


def drafts():
    section_is_draft = False
    with open(TABLE, encoding="utf-8-sig") as table:
        for line in table.read().splitlines():
            if line.startswith("# ----"):
                section_is_draft = "draft" in line.lower()
                continue
            cells = line.split("\t")
            if line.startswith("#") or len(cells) < 3:
                continue
            if section_is_draft or (len(cells) > 3 and "draft" in cells[3].lower()):
                yield cells[0], cells[1], cells[2]


def group_of(key):
    for group in GROUPS:
        if group[0] == "ach_general":
            if key.startswith("ach_") and not any(key.startswith(p) for g in GROUPS for p in (g[5] or ()) if p.startswith("ach_")):
                return "ach_general"
        elif key.startswith(group[5]):
            return group[0]
    return "other"


def picture(folder, name):
    if not folder or not name or not os.path.exists(os.path.join(folder, name)):
        return ""
    from PIL import Image
    image = Image.open(os.path.join(folder, name)).convert("RGB")
    image.thumbnail((900, 900))
    data = io.BytesIO()
    image.save(data, "JPEG", quality=82)
    return '<img loading="lazy" alt="Ekranın örneği" src="data:image/jpeg;base64,%s">' % base64.b64encode(data.getvalue()).decode()


def shown(text):
    text = html.escape(text.replace("\\n", " ⏎ "))
    return re.sub(r"(\{\w+\})", r"<i>\1</i>", text)


CSS = """
:root{--bg:#f6f4f0;--card:#fff;--ink:#211d1a;--dim:#6d655d;--line:#e2dcd3;--ok:#2c7a4b;--okbg:#e6f3ea;--edit:#a4560b;--editbg:#fdf0df;--accent:#a4560b}
@media(prefers-color-scheme:dark){:root{--bg:#171412;--card:#211d1a;--ink:#f1ebe4;--dim:#a89d92;--line:#3a332d;--ok:#7fd1a0;--okbg:#1d3326;--edit:#f0b070;--editbg:#3a2814;--accent:#f0a050}}
*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--ink);font:16px/1.5 system-ui,"Segoe UI",sans-serif}
main{max-width:860px;margin:0 auto;padding:28px 16px 120px}h1{font-size:28px;line-height:1.2;margin:0 0 8px;text-wrap:balance}
h2{font-size:20px;margin:0}p{margin:6px 0;max-width:68ch}.dim{color:var(--dim)}
section{margin-top:36px}.head{display:flex;gap:12px;align-items:center;justify-content:space-between;flex-wrap:wrap}
section>img{display:block;max-width:100%;max-height:420px;border-radius:8px;border:1px solid var(--line);margin:12px 0}
.rows{background:var(--card);border:1px solid var(--line);border-radius:10px;margin-top:12px}
.row{padding:12px 14px;border-top:1px solid var(--line);display:grid;grid-template-columns:1fr auto;gap:4px 12px;align-items:start}
.ask.rows{border-color:var(--accent);overflow:hidden}.row:first-child{border-top:0}.tr{font-size:18px;overflow-wrap:anywhere}.en{color:var(--dim);font-size:14px;overflow-wrap:anywhere}i{color:var(--dim);font-size:.85em}
button{font:inherit;font-size:14px;min-height:40px;padding:6px 14px;border-radius:8px;border:1px solid var(--line);background:transparent;color:var(--ink);cursor:pointer;white-space:nowrap}
button:hover{border-color:var(--dim)}button:focus-visible,textarea:focus-visible{outline:2px solid var(--accent);outline-offset:2px}
.acts{display:flex;gap:8px;grid-row:span 2}.row.ok{background:var(--okbg)}.row.ok .yes{color:var(--ok);border-color:var(--ok);font-weight:600}
.row.edit{background:var(--editbg)}.row.edit .no{color:var(--edit);border-color:var(--edit);font-weight:600}
textarea{grid-column:1/-1;font:inherit;width:100%;min-height:56px;padding:8px 10px;border-radius:8px;border:1px solid var(--edit);background:var(--card);color:var(--ink);display:none}
.row.edit textarea{display:block}
.bar{position:fixed;left:0;right:0;bottom:0;background:var(--card);border-top:1px solid var(--line);padding:10px 16px;display:flex;gap:12px;align-items:center;justify-content:center;flex-wrap:wrap}
.bar button{background:var(--accent);color:var(--bg);border-color:var(--accent);font-weight:600}
@media(max-width:560px){.row{grid-template-columns:1fr}.acts{grid-row:auto}}
"""

JS = """
const KEY='cryptforge-turkish-review';let state={};try{state=JSON.parse(localStorage.getItem(KEY))||{}}catch(e){}
const rows=[...document.querySelectorAll('.row')];
function save(){try{localStorage.setItem(KEY,JSON.stringify(state))}catch(e){}paint()}
function paint(){let ok=0,edit=0;for(const r of rows){const s=state[r.dataset.key]&&state[r.dataset.key].was===r.dataset.tr?state[r.dataset.key]:null;
r.classList.toggle('ok',!!s&&s.v==='ok');r.classList.toggle('edit',!!s&&s.v==='edit');if(s&&s.v==='ok')ok++;if(s&&s.v==='edit')edit++;
r.querySelector('.yes').setAttribute('aria-pressed',!!s&&s.v==='ok');r.querySelector('.no').setAttribute('aria-pressed',!!s&&s.v==='edit');
const t=r.querySelector('textarea');if(s&&s.v==='edit'&&document.activeElement!==t)t.value=s.text}
document.getElementById('count').textContent=ok+' doğru, '+edit+' düzeltme, '+(rows.length-ok-edit)+' bekliyor'}
for(const r of rows){const k=r.dataset.key,t=r.querySelector('textarea');
r.querySelector('.yes').onclick=()=>{state[k]={v:'ok',was:r.dataset.tr};save()};
r.querySelector('.no').onclick=()=>{state[k]={v:'edit',was:r.dataset.tr,text:r.dataset.tr};save();t.value=r.dataset.tr;t.focus()};
t.oninput=()=>{state[k]={v:'edit',was:r.dataset.tr,text:t.value};save()}}
for(const b of document.querySelectorAll('.all'))b.onclick=()=>{for(const r of b.closest('section').querySelectorAll('.rows:not(.ask) .row'))if(!r.classList.contains('edit'))state[r.dataset.key]={v:'ok',was:r.dataset.tr};save()};
document.getElementById('copy').onclick=async()=>{const say=document.getElementById('said');const ok=[],ed=[],wait=[];
for(const r of rows){const k=r.dataset.key;if(r.classList.contains('ok'))ok.push(k);else if(r.classList.contains('edit'))ed.push(k+' = '+state[k].text);else wait.push(k)}
const text='DÜZELTMELER ('+ed.length+')\\n'+ed.join('\\n')+'\\n\\nDOĞRU ('+ok.length+')\\n'+ok.join(', ')+'\\n\\nBAKILMADI ('+wait.length+')\\n'+wait.join(', ');
try{await navigator.clipboard.writeText(text);say.textContent='Kopyalandı. Sohbete yapıştır.'}catch(e){const o=document.getElementById('out');o.style.display='block';o.value=text;o.focus();o.select();say.textContent='Aşağıdaki metni kopyala.'}};
paint();
"""


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    pictures = sys.argv[2] if len(sys.argv) > 2 else None
    by_group = {}
    for key, en, tr in drafts():
        by_group.setdefault(group_of(key), []).append((key, en, tr))
    total = sum(len(rows) for rows in by_group.values())
    parts = []
    for name, title, where, image, questions, _ in GROUPS:
        rows = by_group.get(name)
        if not rows:
            continue
        parts.append('<section><div class="head"><h2>%s <span class="dim">(%d)</span></h2><button class="all">Bu grubun hepsi doğru</button></div>'
                     % (html.escape(title), len(rows)))
        if where:
            parts.append('<p class="dim">%s</p>' % html.escape(where))
        parts.append(picture(pictures, image))
        for number, question in enumerate(questions, 1):
            parts.append('<div class="rows ask"><div class="row" data-key="soru.%s.%d" data-tr=""><div><b>Soru:</b> %s</div><div class="acts">'
                         '<button class="yes">Önerin olsun</button><button class="no">Başka</button></div><textarea aria-label="Cevabın"></textarea>'
                         '</div></div>' % (name, number, html.escape(question)))
        parts.append('<div class="rows">')
        for key, en, tr in rows:
            parts.append('<div class="row" data-key="%s" data-tr="%s"><div class="tr">%s</div><div class="acts"><button class="yes">Doğru</button>'
                         '<button class="no">Düzelt</button></div><div class="en">%s</div><textarea aria-label="Doğrusu"></textarea></div>'
                         % (html.escape(key, True), html.escape(tr, True), shown(tr), shown(en)))
        parts.append('</div></section>')
    page = ('<!DOCTYPE html><html lang="tr"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">'
            '<title>Cryptforge: onay bekleyen Türkçe metinler</title><style>%s</style><main><h1>Onay bekleyen Türkçe metinler</h1>'
            '<p>%d satır ve birkaç soru. Doğruysa “Doğru”, değilse “Düzelt” de ve doğrusunu yaz. Bitince alttaki düğmeyle cevaplarını kopyalayıp sohbete '
            'yapıştır. Yarıda bırakabilirsin; bu tarayıcı cevaplarını hatırlar.</p>'
            '<p class="dim">Üstte Türkçesi, altta İngilizcesi var. <i>{0}</i> gibi parçaların yerine oyunda bir ad ya da sayı gelir; onları '
            'olduğu gibi bırak. Bu metinlerin hiçbiri bugünkü sürümde oyuncuya görünmüyor.</p>%s'
            '<textarea id="out" readonly aria-label="Cevapların" style="min-height:200px;margin-top:24px"></textarea></main>'
            '<div class="bar"><span id="count" aria-live="polite"></span><button id="copy">Cevaplarımı kopyala</button>'
            '<span id="said" class="dim" aria-live="polite"></span></div><script>%s</script></html>') % (CSS, total, "".join(parts), JS)
    with open(sys.argv[1], "w", encoding="utf-8", newline="\n") as out:
        out.write(page)
    print(json.dumps({"rows": total, "groups": {k: len(v) for k, v in by_group.items()}, "bytes": len(page.encode())}))


if __name__ == "__main__":
    main()
