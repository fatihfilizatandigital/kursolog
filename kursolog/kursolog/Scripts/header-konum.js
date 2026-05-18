/**
 * Header: TR il/ilçe özeti, modal ile düzenleme, localStorage + Nominatim.
 * Ana sayfa gizli alanları (homeLat, homeLng, homeHiddenSehir, homeHiddenIlce) ile senkron.
 * Kategori kurs sayfası (katFiltSehir, katFiltIlce, katLat, katLng) ile aynı durumu paylaşır;
 * window.kursologLocationNavigateStayOnPage === true iken "Kaydet" mevcut sayfayı konum parametreleriyle yeniler.
 */
(function (window, document) {
    'use strict';

    var LS_IL = 'kursolog_loc_il';
    var LS_ILCE = 'kursolog_loc_ilce';
    var LS_LAT = 'kursolog_loc_lat';
    var LS_LNG = 'kursolog_loc_lng';
    var LS_SRC = 'kursolog_loc_src';

    var rows = [];
    var dataUrl = '';

    function norm(s) {
        return String(s || '')
            .toLocaleLowerCase('tr-TR')
            .replace(/\s+/g, ' ')
            .trim();
    }

    function prettyIlce(s) {
        if (!s) return '';
        var t = String(s).toLocaleLowerCase('tr-TR');
        return t.replace(/(^|[\s'-])(\S)/g, function (_, a, b) {
            return a + b.toLocaleUpperCase('tr-TR');
        });
    }

    function findIlIndex(guess) {
        var g = norm(guess);
        if (!g) return -1;
        var i;
        for (i = 0; i < rows.length; i++) {
            if (norm(rows[i].il_adi) === g) return i;
        }
        for (i = 0; i < rows.length; i++) {
            var il = norm(rows[i].il_adi);
            if (g.indexOf(il) >= 0 || il.indexOf(g) >= 0) return i;
        }
        return -1;
    }

    function findIlceIndex(ilceler, guess) {
        var g = norm(guess);
        if (!g) return -1;
        var i;
        for (i = 0; i < ilceler.length; i++) {
            if (norm(ilceler[i].ilce_adi) === g) return i;
        }
        for (i = 0; i < ilceler.length; i++) {
            var a = norm(ilceler[i].ilce_adi);
            if (g.indexOf(a) >= 0 || a.indexOf(g) >= 0) return i;
        }
        return -1;
    }

    function readState() {
        return {
            il: localStorage.getItem(LS_IL) || '',
            ilce: localStorage.getItem(LS_ILCE) || '',
            lat: localStorage.getItem(LS_LAT) || '',
            lng: localStorage.getItem(LS_LNG) || '',
            src: localStorage.getItem(LS_SRC) || ''
        };
    }

    function writeState(o) {
        if (o.il != null) localStorage.setItem(LS_IL, o.il);
        if (o.ilce != null) localStorage.setItem(LS_ILCE, o.ilce);
        if (o.lat != null) localStorage.setItem(LS_LAT, o.lat);
        if (o.lng != null) localStorage.setItem(LS_LNG, o.lng);
        if (o.src != null) localStorage.setItem(LS_SRC, o.src);
    }

    function clearState() {
        [LS_IL, LS_ILCE, LS_LAT, LS_LNG, LS_SRC].forEach(function (k) {
            localStorage.removeItem(k);
        });
    }

    function mergeUrlIntoState() {
        var p = new URLSearchParams(window.location.search);
        var sehir = p.get('sehir');
        var ilce = p.get('ilce');
        var lat = p.get('lat');
        var lng = p.get('lng');
        if (!sehir && !ilce && !lat && !lng) return false;
        if (sehir) writeState({ il: sehir, src: 'url' });
        if (p.has('ilce')) writeState({ ilce: ilce || '' });
        if (lat) writeState({ lat: lat });
        if (lng) writeState({ lng: lng });
        return true;
    }

    function hadUrlLocation() {
        var p = new URLSearchParams(window.location.search);
        return !!(p.get('sehir') || p.get('ilce') || p.get('lat') || p.get('lng'));
    }

    function setHint(t) {
        var el = document.getElementById('headerKonumHint');
        if (el) el.textContent = t || '';
    }

    function updateHeaderLabel() {
        var el = document.getElementById('headerKonumOzeti');
        if (!el) return;
        var st = readState();
        if (st.il) {
            el.textContent = st.il + (st.ilce ? ' · ' + st.ilce : '');
            el.setAttribute('title', el.textContent);
        } else if (st.lat && st.lng) {
            el.textContent = 'GPS · ' + Number(st.lat).toFixed(3) + ', ' + Number(st.lng).toFixed(3);
            el.setAttribute('title', el.textContent);
        } else {
            el.textContent = 'Konum seçilmedi';
            el.setAttribute('title', 'Üstteki Değiştir ile il seçebilir veya GPS kullanabilirsiniz.');
        }
    }

    function syncHomeForm() {
        var st = readState();
        var latEl = document.getElementById('homeLat');
        var lngEl = document.getElementById('homeLng');
        var sehirEl = document.getElementById('homeHiddenSehir');
        var ilceEl = document.getElementById('homeHiddenIlce');
        if (latEl && lngEl && sehirEl && ilceEl) {
            latEl.value = st.lat || '';
            lngEl.value = st.lng || '';
            sehirEl.value = st.il || '';
            ilceEl.value = st.ilce || '';
        }
        var katLat = document.getElementById('katLat');
        var katLng = document.getElementById('katLng');
        if (katLat && katLng) {
            katLat.value = st.lat || '';
            katLng.value = st.lng || '';
        }
    }

    function nominatimReverse(lat, lng) {
        var url = 'https://nominatim.openstreetmap.org/reverse?format=jsonv2&lat=' + encodeURIComponent(lat) + '&lon=' + encodeURIComponent(lng) + '&accept-language=tr';
        return fetch(url, { headers: { Accept: 'application/json' } }).then(function (r) { return r.json(); });
    }

    function nominatimSearch(query) {
        var url = 'https://nominatim.openstreetmap.org/search?format=jsonv2&limit=1&q=' + encodeURIComponent(query);
        return fetch(url, { headers: { Accept: 'application/json' } })
            .then(function (r) { return r.json(); })
            .then(function (arr) {
                if (arr && arr[0] && arr[0].lat != null && arr[0].lon != null) {
                    return { lat: parseFloat(arr[0].lat, 10), lng: parseFloat(arr[0].lon, 10) };
                }
                return null;
            })
            .catch(function () { return null; });
    }

    function applyReverseAddress(addr) {
        if (!addr) return;
        var ilGuess = addr.state || addr.province || addr.region || '';
        var ilceGuess = addr.county || addr.city_district || addr.town || addr.city || addr.suburb || addr.village || '';
        var idx = findIlIndex(ilGuess);
        if (idx >= 0) {
            var ilAd = rows[idx].il_adi;
            writeState({ il: ilAd, src: 'gps' });
            if (ilceGuess && rows[idx].ilceler) {
                var j = findIlceIndex(rows[idx].ilceler, ilceGuess);
                if (j >= 0) {
                    writeState({ ilce: prettyIlce(rows[idx].ilceler[j].ilce_adi) });
                }
            }
        }
    }

    function fillIlcelerForSelect(selIlce, ilIdx) {
        if (!selIlce) return;
        while (selIlce.options.length) selIlce.remove(0);
        selIlce.appendChild(new Option('İlçe seçin (isteğe bağlı)', ''));
        if (ilIdx < 0 || !rows[ilIdx] || !rows[ilIdx].ilceler) return;
        var list = rows[ilIdx].ilceler.slice().sort(function (a, b) {
            return a.ilce_adi.localeCompare(b.ilce_adi, 'tr');
        });
        list.forEach(function (x) {
            var label = prettyIlce(x.ilce_adi);
            selIlce.appendChild(new Option(label, label));
        });
    }

    function fillIlceler(ilIdx) {
        fillIlcelerForSelect(document.getElementById('headerKonumIlce'), ilIdx);
    }

    function fillKatIlceler(ilIdx) {
        fillIlcelerForSelect(document.getElementById('katFiltIlce'), ilIdx);
    }

    function syncModalFromState() {
        var selIl = document.getElementById('headerKonumIl');
        var selIlce = document.getElementById('headerKonumIlce');
        if (!selIl || !selIlce || !rows.length) return;
        var st = readState();
        var idx = findIlIndex(st.il);
        if (idx >= 0) {
            selIl.selectedIndex = idx + 1;
            fillIlceler(idx);
            if (st.ilce) {
                var j = findIlceIndex(rows[idx].ilceler, st.ilce);
                if (j >= 0) selIlce.selectedIndex = j + 1;
            }
        } else {
            selIl.selectedIndex = 0;
            fillIlceler(-1);
        }
    }

    function syncKatFormFromState() {
        var selIl = document.getElementById('katFiltSehir');
        var selIlce = document.getElementById('katFiltIlce');
        if (!selIl || !selIlce || !rows.length) return;
        var st = readState();
        var idx = findIlIndex(st.il);
        if (idx >= 0) {
            selIl.selectedIndex = idx + 1;
            fillKatIlceler(idx);
            if (st.ilce) {
                var j = findIlceIndex(rows[idx].ilceler, st.ilce);
                if (j >= 0) selIlce.selectedIndex = j + 1;
            }
        } else {
            selIl.selectedIndex = 0;
            fillKatIlceler(-1);
        }
        var katLat = document.getElementById('katLat');
        var katLng = document.getElementById('katLng');
        if (katLat) katLat.value = st.lat || '';
        if (katLng) katLng.value = st.lng || '';
    }

    function navigateApply() {
        var st = readState();
        if (window.kursologLocationNavigateStayOnPage) {
            var u = new URL(window.location.href);
            ['sehir', 'ilce', 'lat', 'lng'].forEach(function (k) { u.searchParams.delete(k); });
            if (st.il) u.searchParams.set('sehir', st.il);
            if (st.ilce) u.searchParams.set('ilce', st.ilce);
            if (st.lat) u.searchParams.set('lat', st.lat);
            if (st.lng) u.searchParams.set('lng', st.lng);
            var qKat = document.querySelector('#katFiltForm input[name="q"]');
            if (qKat) {
                if (qKat.value) u.searchParams.set('q', qKat.value);
                else u.searchParams.delete('q');
            }
            window.location.assign(u.toString());
            return;
        }
        var base = window.kursologHomeIndexUrl;
        if (!base) {
            updateHeaderLabel();
            syncHomeForm();
            return;
        }
        var u;
        try {
            u = new URL(base, window.location.href);
        } catch (e) {
            u = new URL(window.location.origin + base);
        }
        ['sehir', 'ilce', 'lat', 'lng'].forEach(function (k) { u.searchParams.delete(k); });
        if (st.il) u.searchParams.set('sehir', st.il);
        if (st.ilce) u.searchParams.set('ilce', st.ilce);
        if (st.lat) u.searchParams.set('lat', st.lat);
        if (st.lng) u.searchParams.set('lng', st.lng);
        var qEl = document.querySelector('#homeAramaForm input[name="q"]');
        if (qEl && qEl.value) u.searchParams.set('q', qEl.value);
        var pop = document.querySelector('#homeAramaForm input[name="populer"]');
        if (pop && pop.value) u.searchParams.set('populer', pop.value);
        window.location.assign(u.toString());
    }

    function runGpsInModal() {
        if (!navigator.geolocation) {
            setHint('Tarayıcı konum desteklemiyor.');
            return;
        }
        setHint('Konum isteniyor…');
        navigator.geolocation.getCurrentPosition(
            function (pos) {
                var lat = pos.coords.latitude;
                var lng = pos.coords.longitude;
                writeState({ lat: String(lat), lng: String(lng), src: 'gps' });
                nominatimReverse(lat, lng).then(function (data) {
                    if (data && data.address) applyReverseAddress(data.address);
                    syncModalFromState();
                    syncKatFormFromState();
                    setHint('GPS konumu ve il/ilçe tahmini güncellendi. Kaydet ile uygulayın.');
                }).catch(function () {
                    setHint('Koordinat alındı; adres çözümlemesi başarısız.');
                });
            },
            function () {
                setHint('Konum izni verilmedi veya alınamadı.');
            },
            { enableHighAccuracy: true, timeout: 15000 }
        );
    }

    function tryAutoGpsIfGranted() {
        if (hadUrlLocation()) return;
        var st = readState();
        if (st.src === 'manual' && st.il) return;
        if (!navigator.geolocation || !navigator.permissions || !navigator.permissions.query) return;
        navigator.permissions.query({ name: 'geolocation' }).then(function (result) {
            if (result.state !== 'granted') return;
            setHint('');
            navigator.geolocation.getCurrentPosition(
                function (pos) {
                    var lat = pos.coords.latitude;
                    var lng = pos.coords.longitude;
                    writeState({ lat: String(lat), lng: String(lng), src: 'gps' });
                    nominatimReverse(lat, lng).then(function (data) {
                        if (data && data.address) applyReverseAddress(data.address);
                        updateHeaderLabel();
                        syncHomeForm();
                        syncKatFormFromState();
                    }).catch(function () {
                        updateHeaderLabel();
                        syncHomeForm();
                        syncKatFormFromState();
                    });
                },
                function () { },
                { enableHighAccuracy: true, timeout: 12000 }
            );
        }).catch(function () { });
    }

    function initStateFromPage() {
        if (mergeUrlIntoState()) return;
        var sehirEl = document.getElementById('homeHiddenSehir');
        var ilceEl = document.getElementById('homeHiddenIlce');
        var latEl = document.getElementById('homeLat');
        var lngEl = document.getElementById('homeLng');
        if (sehirEl) {
            var sv = (sehirEl.value || '').trim();
            var iv = ilceEl ? (ilceEl.value || '').trim() : '';
            var lv = latEl ? (latEl.value || '').trim().replace(',', '.') : '';
            var gv = lngEl ? (lngEl.value || '').trim().replace(',', '.') : '';
            if (sv || iv || lv || gv) {
                writeState({ il: sv, ilce: iv, lat: lv, lng: gv, src: '' });
            }
            return;
        }
        var katLat = document.getElementById('katLat');
        var katLng = document.getElementById('katLng');
        if (katLat && katLng) {
            var klv = (katLat.value || '').trim().replace(',', '.');
            var kgv = (katLng.value || '').trim().replace(',', '.');
            if (klv || kgv) {
                writeState({ lat: klv, lng: kgv, src: '' });
            }
        }
    }

    function readKatFormIntoStateFromSelectsThenCoords(cb) {
        var katIl = document.getElementById('katFiltSehir');
        var katIlce = document.getElementById('katFiltIlce');
        if (!katIl) {
            if (cb) cb();
            return;
        }
        var idx = katIl.selectedIndex - 1;
        var ilAd = idx >= 0 && rows[idx] ? rows[idx].il_adi : '';
        var ilceVal = katIlce && katIlce.value ? katIlce.value : '';
        if (!ilAd) {
            var kLatEl = document.getElementById('katLat');
            var kLngEl = document.getElementById('katLng');
            writeState({
                il: '',
                ilce: '',
                lat: kLatEl ? (kLatEl.value || '').trim().replace(',', '.') : '',
                lng: kLngEl ? (kLngEl.value || '').trim().replace(',', '.') : '',
                src: ''
            });
            if (cb) cb();
            return;
        }
        var q = ilceVal ? (ilceVal + ', ' + ilAd + ', Turkey') : (ilAd + ', Turkey');
        nominatimSearch(q).then(function (pt) {
            if (pt) {
                writeState({
                    il: ilAd,
                    ilce: ilceVal,
                    lat: String(pt.lat),
                    lng: String(pt.lng),
                    src: 'manual'
                });
            } else {
                writeState({ il: ilAd, ilce: ilceVal, lat: '', lng: '', src: 'manual' });
            }
            if (cb) cb();
        });
    }

    var katKonumTimer = null;
    function scheduleKatKonumSyncFromSelects() {
        clearTimeout(katKonumTimer);
        katKonumTimer = setTimeout(function () {
            readKatFormIntoStateFromSelectsThenCoords(function () {
                syncModalFromState();
                updateHeaderLabel();
                syncHomeForm();
                syncKatFormFromState();
            });
        }, 350);
    }

    function wireKatFiltKonumEvents() {
        var katIl = document.getElementById('katFiltSehir');
        var katIlce = document.getElementById('katFiltIlce');
        var katForm = document.getElementById('katFiltForm');
        if (!katIl || !katIlce) return;
        if (katIl.getAttribute('data-kursolog-kat-konum-wired') === '1') return;
        katIl.setAttribute('data-kursolog-kat-konum-wired', '1');
        katIl.addEventListener('change', function () {
            var idx = katIl.selectedIndex - 1;
            fillKatIlceler(idx);
            scheduleKatKonumSyncFromSelects();
        });
        katIlce.addEventListener('change', function () {
            scheduleKatKonumSyncFromSelects();
        });
        if (katForm && katForm.getAttribute('data-kursolog-kat-submit-wired') !== '1') {
            katForm.setAttribute('data-kursolog-kat-submit-wired', '1');
            katForm.addEventListener('submit', function (ev) {
                ev.preventDefault();
                readKatFormIntoStateFromSelectsThenCoords(function () {
                    syncModalFromState();
                    updateHeaderLabel();
                    syncHomeForm();
                    syncKatFormFromState();
                    HTMLFormElement.prototype.submit.call(katForm);
                });
            });
        }
    }

    var headerKonumWired = false;
    function wireEvents() {
        if (headerKonumWired) return;
        headerKonumWired = true;
        var selIl = document.getElementById('headerKonumIl');
        var selIlce = document.getElementById('headerKonumIlce');
        var btnGps = document.getElementById('headerKonumGpsBtn');
        var btnKaydet = document.getElementById('headerKonumKaydetBtn');
        var modal = document.getElementById('headerKonumModal');

        if (selIl) {
            selIl.addEventListener('change', function () {
                var idx = selIl.selectedIndex - 1;
                fillIlceler(idx);
            });
        }
        if (btnGps) btnGps.addEventListener('click', runGpsInModal);
        if (btnKaydet) {
            btnKaydet.addEventListener('click', function () {
                var idx = selIl ? selIl.selectedIndex - 1 : -1;
                var ilAd = idx >= 0 && rows[idx] ? rows[idx].il_adi : '';
                var ilceVal = selIlce && selIlce.value ? selIlce.value : '';
                if (!ilAd) {
                    setHint('Önce il seçin veya GPS kullanın.');
                    return;
                }
                var q = ilceVal ? (ilceVal + ', ' + ilAd + ', Turkey') : (ilAd + ', Turkey');
                setHint('Koordinat aranıyor…');
                nominatimSearch(q).then(function (pt) {
                    if (pt) {
                        writeState({
                            il: ilAd,
                            ilce: ilceVal,
                            lat: String(pt.lat),
                            lng: String(pt.lng),
                            src: 'manual'
                        });
                    } else {
                        writeState({ il: ilAd, ilce: ilceVal, lat: '', lng: '', src: 'manual' });
                    }
                    var m = modal && window.bootstrap ? window.bootstrap.Modal.getInstance(modal) : null;
                    if (m) m.hide();
                    navigateApply();
                });
            });
        }
        if (modal) {
            modal.addEventListener('show.bs.modal', function () {
                syncModalFromState();
                setHint('');
            });
        }

        var form = document.getElementById('homeAramaForm');
        if (form) {
            form.addEventListener('submit', function () {
                syncHomeForm();
            });
        }

        var temiz = document.getElementById('homeTemizleLink');
        if (temiz) {
            temiz.addEventListener('click', function () {
                clearState();
            });
        }
    }

    function boot() {
        dataUrl = window.kursologIlIlceUrl || '';
        if (!dataUrl) return;
        initStateFromPage();
        updateHeaderLabel();
        syncHomeForm();
        wireEvents();

        fetch(dataUrl, { credentials: 'same-origin' })
            .then(function (r) {
                if (!r.ok) throw new Error('HTTP ' + r.status);
                return r.json();
            })
            .then(function (json) {
                rows = (json && json.data) ? json.data.slice() : [];
                rows.sort(function (a, b) {
                    return a.il_adi.localeCompare(b.il_adi, 'tr');
                });
                var selIl = document.getElementById('headerKonumIl');
                if (!selIl) return;
                selIl.innerHTML = '';
                selIl.appendChild(new Option('İl seçin', ''));
                rows.forEach(function (x) {
                    selIl.appendChild(new Option(x.il_adi, x.il_adi));
                });
                var katIl = document.getElementById('katFiltSehir');
                if (katIl) {
                    katIl.innerHTML = '';
                    katIl.appendChild(new Option('İl seçin', ''));
                    rows.forEach(function (x) {
                        katIl.appendChild(new Option(x.il_adi, x.il_adi));
                    });
                }
                fillIlceler(-1);
                fillKatIlceler(-1);
                syncModalFromState();
                syncKatFormFromState();
                updateHeaderLabel();
                syncHomeForm();
                wireKatFiltKonumEvents();
                tryAutoGpsIfGranted();
            })
            .catch(function () {
                var el = document.getElementById('headerKonumOzeti');
                if (el) el.textContent = 'İl listesi yüklenemedi';
            });
    }

    window.kursologSyncHomeSearchLocation = syncHomeForm;
    window.kursologClearSavedLocation = clearState;
    window.kursologSyncKatFormFromState = syncKatFormFromState;

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', boot);
    } else {
        boot();
    }
}(window, document));
