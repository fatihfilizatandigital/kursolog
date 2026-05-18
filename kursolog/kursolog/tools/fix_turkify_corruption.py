# -*- coding: utf-8 -*-
"""Revert Turkish chars mistakenly applied to C# identifiers, routes, form keys."""
from __future__ import annotations

import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]

FIXES: list[tuple[str, str]] = sorted(
    {
        ("KurumİlanlarimGeçmiş", "KurumIlanlarimGecmis"),
        ("KurumİlanlarimTaslak", "KurumIlanlarimTaslak"),
        ("Kurumİlanlarim", "KurumIlanlarim"),
        ("KurumİlanDüzenle", "KurumIlanDuzenle"),
        ("KurumİlanEkle", "KurumIlanEkle"),
        ("KurumİlanModel", "KurumIlanModel"),
        ("ViewBag.KurumİlanSekmesi", "ViewBag.KurumIlanSekmesi"),
        ("KurumSatışÖzetiViewModel", "KurumSatisOzetiViewModel"),
        ("KurumSatışÖzeti", "KurumSatisOzeti"),
        ("KurumKursÖğrencileriViewModel", "KurumKursOgrencileriViewModel"),
        ("KurumKursÖğrenciSohbet", "KurumKursOgrenciSohbet"),
        ("KurumKursÖğrencileri", "KurumKursOgrencileri"),
        ("KurumKursDüzenleViewModel", "KurumKursDuzenleViewModel"),
        ("KurumKursDüzenle", "KurumKursDuzenle"),
        ("KurumŞifreDegistir", "KurumSifreDegistir"),
        ("KurumÜrünYetkiYönetimViewModel", "KurumUrunYetkiYonetimViewModel"),
        ("KurumÜrünIzinleri", "KurumUrunIzinleri"),
        ("KurumÜrünDüzenle", "KurumUrunDuzenle"),
        ("KurumÜrünEkle", "KurumUrunEkle"),
        ("KurumÜrünlerim", "KurumUrunlerim"),
        ("KurumÜrünMesaj", "KurumUrunMesaj"),
        ("KurumÜrünModel", "KurumUrunModel"),
        ("ViewBag.KurumÜrünler", "ViewBag.KurumUrunler"),
        ("ViewBag.FormÜrünId", "ViewBag.FormUrunId"),
        ("ViewBag.FormİlanBaşlangicTarihi", "ViewBag.FormIlanBaslangicTarihi"),
        ("ViewBag.FormİlanBitisTarihi", "ViewBag.FormIlanBitisTarihi"),
        ("ViewBag.FormİlanEkAciklama", "ViewBag.FormIlanEkAciklama"),
        ("ViewBag.FormAcikArtirmaBaşlangicTeklif", "ViewBag.FormAcikArtirmaBaslangicTeklif"),
        ("ViewBag.FormAcikArtirmaBaşlangic", "ViewBag.FormAcikArtirmaBaslangic"),
        ("Request.Form[\"ilanBaşlangicTarihi\"]", 'Request.Form["ilanBaslangicTarihi"]'),
        ("Request.Form[\"ürünId\"]", 'Request.Form["urunId"]'),
        ('name="ilanBaşlangicTarihi"', 'name="ilanBaslangicTarihi"'),
        ('id="ilanBaşlangicTarihi"', 'id="ilanBaslangicTarihi"'),
        ('for="ilanBaşlangicTarihi"', 'for="ilanBaslangicTarihi"'),
        ("#ilanBaşlangicTarihi", "#ilanBaslangicTarihi"),
        ('name="İlanBaşlangicTarihi"', 'name="ilanBaslangicTarihi"'),
        ('name="ürünId"', 'name="urunId"'),
        ('id="ürünId"', 'id="urunId"'),
        ('for="ürünId"', 'for="urunId"'),
        ("document.getElementById('ürünId')", "document.getElementById('urunId')"),
        ('name="SatışTipi"', 'name="satisTipi"'),
        ('name="AuctionBaşlangicTarihi"', 'name="auctionBaslangicTarihi"'),
        ('name="AuctionBaşlangicTeklifTutari"', 'name="auctionBaslangicTeklifTutari"'),
        ("new { ürünId", "new { urunId"),
        ("öğrenciId", "ogrenciId"),
        ("Model.İlanÖzetHazir", "Model.IlanOzetHazir"),
        ("Model.İlanToplam", "Model.IlanToplam"),
        ("Model.İlanAktif", "Model.IlanAktif"),
        ("Model.İlanTaslak", "Model.IlanTaslak"),
        ("Model.İlanSilindi", "Model.IlanSilindi"),
        ("Model.ÜrünAd", "Model.UrunAd"),
        ("Model.ÜrünId", "Model.UrunId"),
        ("Model.Ürünler", "Model.Urunler"),
        ("Model.ÜrünIzinleri", "Model.UrunIzinleri"),
        ("u.ÜrünId", "u.UrunId"),
        ("@u.ÜrünId", "@u.UrunId"),
        ("Model.İlanBaşlangicTarihi", "Model.IlanBaslangicTarihi"),
        ("Model.İlanBitisTarihi", "Model.IlanBitisTarihi"),
        ("Model.İlanEkAciklama", "Model.IlanEkAciklama"),
        ("Model.İlanHemenAlFiyat", "Model.IlanHemenAlFiyat"),
        ("Model.KayıtlıÖğrenciSayisi", "Model.KayitliOgrenciSayisi"),
        ("k.KayıtlıÖğrenciSayisi", "k.KayitliOgrenciSayisi"),
        ("ku.KayıtlıÖğrenciSayisi", "ku.KayitliOgrenciSayisi"),
        ("k.İlanBaşlangicTarihi", "k.IlanBaslangicTarihi"),
        ("k.İlanBitisTarihi", "k.IlanBitisTarihi"),
        ("k.İlanEkAciklama", "k.IlanEkAciklama"),
        ("il.İlanBitisTarihi", "il.IlanBitisTarihi"),
        ("Model.AuctionBaşlangicTarihi", "Model.AuctionBaslangicTarihi"),
        ("Model.AuctionBaşlangicTeklifTutari", "Model.AuctionBaslangicTeklifTutari"),
        ("Model.Auction.BaşlangicTeklifTutari", "Model.Auction.BaslangicTeklifTutari"),
        ("@t.BaşlangicUtc", "@t.BaslangicUtc"),
        ("@s.BaşlangicUtc", "@s.BaslangicUtc"),
        ("kursYönetimiAktif", "kursYonetimiAktif"),
        ("ilanGeçmişAktif", "ilanGecmisAktif"),
        ("ürünAktif", "urunAktif"),
        ("kurumÜrünler", "kurumUrunler"),
        ("formÜrünId", "formUrunId"),
        ("formİlanBaşlangicTarihi", "formIlanBaslangicTarihi"),
        ("formAcikArtirmaBaşlangicTeklif", "formAcikArtirmaBaslangicTeklif"),
        ("formAcikArtirmaBaşlangic", "formAcikArtirmaBaslangic"),
        ("foreach (var ürün", "foreach (var urun"),
        ("var özet", "var ozet"),
        ("ÖzetEtiket", "OzetEtiket"),
        ("SatışEtiket", "SatisEtiket"),
        ("ılan.", "ilan."),
        ("(ılan.", "(ilan."),
        ("SatisEtiket(ılan", "SatisEtiket(ilan"),
        ("OzetEtiket(ılan", "OzetEtiket(ilan"),
        ("ViewBag.İlanListeBosMesaji", "ViewBag.IlanListeBosMesaji"),
        ("k.ÖğrenciSayisi", "k.OgrenciSayisi"),
        ("mesaj.ÖğrenciAdSoyad", "mesaj.OgrenciAdSoyad"),
        ("mesaj.ÖğrenciId", "mesaj.OgrenciId"),
        ("x.ÖğrenciAdSoyad", "x.OgrenciAdSoyad"),
        ("x.ÖğrenciId", "x.OgrenciId"),
        ("s.ÖğrenciAdSoyad", "s.OgrenciAdSoyad"),
        ("item.ÖğrenciAdSoyad", "item.OgrenciAdSoyad"),
        ("Model.ToplamÖğrenciSayisi", "Model.ToplamOgrenciSayisi"),
        ("Model.SeçiliTalep", "Model.SeciliTalep"),
        ("vm.SeçiliTalep", "vm.SeciliTalep"),
        ("vm.İşlemdeTalep", "vm.IslemdeTalep"),
        ("Model.İşlemdeTalep", "Model.IslemdeTalep"),
        ("var seçiliTalep", "var seciliTalep"),
        ("SeciliTalep.OluşturmaTarihi", "SeciliTalep.OlusturmaTarihi"),
        ("SeçiliTalep.OluşturmaTarihi", "SeciliTalep.OlusturmaTarihi"),
        ("SeçiliTalep.İçerik", "SeciliTalep.Icerik"),
        ('Url.Action("Ürünler"', 'Url.Action("Urunler"'),
        ('Url.Action("ÜrünEkle"', 'Url.Action("UrunEkle"'),
        ('Url.Action("ÜrünDüzenle"', 'Url.Action("UrunDuzenle"'),
        ('Url.Action("ÜrünYetkiliKurumlar"', 'Url.Action("UrunYetkiliKurumlar"'),
        ('Url.Action("ÖdemelerCsv"', 'Url.Action("OdemelerCsv"'),
        ('activeAction == "Ürünler"', 'activeAction == "Urunler"'),
        ('activeAction == "ÜrünEkle"', 'activeAction == "UrunEkle"'),
        ('activeAction == "ÜrünDüzenle"', 'activeAction == "UrunDuzenle"'),
        ('activeAction == "ÜrünYetkiliKurumlar"', 'activeAction == "UrunYetkiliKurumlar"'),
        ('activeAction == "KurumÜrünIzinleri"', 'activeAction == "KurumUrunIzinleri"'),
        ('name="başlangic"', 'name="baslangic"'),
        ("başlangic = Model.Başlangic", "baslangic = Model.Baslangic"),
        ("Model.Başlangic", "Model.Baslangic"),
        ("acikArtirmaBaşlangicTeklif", "acikArtirmaBaslangicTeklif"),
        ("acikArtirmaBaşlangic", "acikArtirmaBaslangic"),
        ("'acikArtirmaBaşlangicTeklif'", "'acikArtirmaBaslangicTeklif'"),
        ("getElementById('acikArtirmaBaşlangicTeklif')", "getElementById('acikArtirmaBaslangicTeklif')"),
        ("getElementById('acikArtirmaBaşlangic')", "getElementById('acikArtirmaBaslangic')"),
        ("data-ürün-ad", "data-urun-ad"),
        ("data-ürün-kisa", "data-urun-kisa"),
        ("data-ürün-aciklama", "data-urun-aciklama"),
        ("data-ürün-fiyat", "data-urun-fiyat"),
        ("getAttribute('data-ürün-ad')", "getAttribute('data-urun-ad')"),
        ("getAttribute('data-ürün-kisa')", "getAttribute('data-urun-kisa')"),
        ("getAttribute('data-ürün-aciklama')", "getAttribute('data-urun-aciklama')"),
        ("getAttribute('data-ürün-fiyat')", "getAttribute('data-urun-fiyat')"),
        ('s == "geçmiş"', 's == "gecmis"'),
        ('TempData["KurumÜrünMesaj"]', 'TempData["KurumUrunMesaj"]'),
        ("Model.ÜrünId", "Model.UrunId"),
    },
    key=lambda x: -len(x[0]),
)


def fix_file(p: Path) -> bool:
    raw = p.read_text(encoding="utf-8")
    s = raw
    for a, b in FIXES:
        s = s.replace(a, b)
    s = s.replace("İlk ürünu", "İlk ürünü")
    s = s.replace("performansıni", "performansını")
    s = s.replace("performansınizi", "performansınızı")
    s = s.replace("Hızlı erisim", "Hızlı erişim")
    s = s.replace("basvürün", "başvurun")
    s = s.replace("Listeye don", "Listeye dön")
    s = s.replace("kataloguna don", "kataloguna dön")
    s = s.replace("Detayli izin", "Detaylı izin")
    if s != raw:
        p.write_text(s, encoding="utf-8")
        return True
    return False


def main() -> int:
    n = 0
    for ext in (".cshtml", ".cs"):
        for p in ROOT.rglob(f"*{ext}"):
            if "tools" in p.parts:
                continue
            if fix_file(p):
                print("fixed", p.relative_to(ROOT))
                n += 1
    print("files:", n)
    return 0


if __name__ == "__main__":
    sys.exit(main())
