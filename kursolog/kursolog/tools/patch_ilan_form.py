import pathlib
import re

REPL = (
    '                <motion.div class="col-md-4 d-flex align-items-end"><div class="form-check">'
    '<input class="form-check-input" type="checkbox" name="Aktif" value="true" '
    '@(Model.Aktif ? "checked" : null) /><label class="form-check-label">Aktif</label></div></div>\n'
    '                @Html.Partial("_KurumIlanSureKontenjan", Model)\n'
)
REPL = REPL.replace('<motion.div', '<motion.div')  # noop
REPL = (
    '                <div class="col-md-4 d-flex align-items-end"><div class="form-check">'
    '<input class="form-check-input" type="checkbox" name="Aktif" value="true" '
    '@(Model.Aktif ? "checked" : null) /><label class="form-check-label">Aktif</label></div></div>\n'
    '                @Html.Partial("_KurumIlanSureKontenjan", Model)\n'
)

PAT = re.compile(
    r'<div class="col-md-4"><label class="form-label">Kontenjan</label>.*?</div>\s*'
    r'<div class="col-md-4 d-flex align-items-end">.*?</div>\s*'
    r'<div class="col-md-6"><label class="form-label">.*?</label>'
    r'<input type="datetime-local" name="IlanBaslangicTarihi"[^/]*/></div>\s*'
    r'<div class="col-md-6"><label class="form-label">.*?</label>'
    r'<input type="datetime-local" name="IlanBitisTarihi"[^/]*/></div>\s*',
    re.DOTALL,
)

base = pathlib.Path(__file__).resolve().parents[1] / 'Views' / 'Account'
for name in ('KurumIlanEkle.cshtml', 'KurumIlanDuzenle.cshtml'):
    p = base / name
    c = p.read_text(encoding='utf-8')
    m = PAT.search(c)
    if not m:
        print('NO MATCH', name)
        continue
    p.write_text(c[:m.start()] + REPL + c[m.end():], encoding='utf-8')
    print('OK', name)
