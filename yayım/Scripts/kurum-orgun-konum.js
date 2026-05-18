/**
 * Örgün kurs konumu: TR il/ilçe (JSON), Leaflet harita, gizli enlem/boylam, isteğe bağlı ters jeokodlama (Nominatim).
 * Veri: snrylmz/il-ilce-json (Content/data/tr-il-ilce.json)
 */
(function (window, document) {
    'use strict';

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

    function findIlIndex(rows, guess) {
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
            var ad = norm(ilceler[i].ilce_adi);
            if (ad === g) return i;
        }
        for (i = 0; i < ilceler.length; i++) {
            var a = norm(ilceler[i].ilce_adi);
            if (g.indexOf(a) >= 0 || a.indexOf(g) >= 0) return i;
        }
        return -1;
    }

    window.initKurumOrgunKonum = function (opts) {
        opts = opts || {};
        var dataUrl = opts.dataUrl;
        var defaultLocation = opts.defaultLocation || {};
        var selIl = document.getElementById(opts.ilSelectId || 'kurumKonumIl');
        var selIlce = document.getElementById(opts.ilceSelectId || 'kurumKonumIlce');
        var adresInput = document.getElementById(opts.adresInputId || 'konumAdres');
        var hLat = document.getElementById(opts.hiddenLatId || 'kurumKonumEnlem');
        var hLng = document.getElementById(opts.hiddenLngId || 'kurumKonumBoylam');
        var mapEl = document.getElementById(opts.mapId || 'kurumKonumMap');
        var btnGeo = document.getElementById(opts.btnGeoId || 'kurumKonumMyLoc');
        var btnApplyDefault = document.getElementById(opts.btnApplyDefaultId || 'kurumHazirKonumUygula');
        var hintEl = document.getElementById(opts.hintId || 'kurumKonumHint');

        if (!dataUrl || !selIl || !selIlce || !hLat || !hLng) return;

        var mapOk = !!(mapEl && typeof L !== 'undefined');
        var rows = [];
        var map, marker;
        var reverseTimer;

        function setHint(t) {
            if (hintEl) hintEl.textContent = t || '';
        }

        function setHidden(lat, lng) {
            if (lat != null && lng != null && !isNaN(lat) && !isNaN(lng)) {
                hLat.value = String(lat).replace(',', '.');
                hLng.value = String(lng).replace(',', '.');
            } else {
                hLat.value = '';
                hLng.value = '';
            }
        }

        function fillIlceler(ilIdx) {
            while (selIlce.options.length) selIlce.remove(0);
            selIlce.appendChild(new Option('İlçe seçin (isteğe bağlı)', ''));
            if (ilIdx < 0 || !rows[ilIdx] || !rows[ilIdx].ilceler) return;
            var list = rows[ilIdx].ilceler.slice().sort(function (a, b) {
                return a.ilce_adi.localeCompare(b.ilce_adi, 'tr');
            });
            list.forEach(function (x) {
                var label = prettyIlce(x.ilce_adi);
                var opt = new Option(label, label);
                selIlce.appendChild(opt);
            });
        }

        function selectIlByName(name) {
            var idx = findIlIndex(rows, name);
            if (idx < 0) return false;
            selIl.selectedIndex = idx + 1;
            fillIlceler(idx);
            return true;
        }

        function selectIlceByName(name) {
            if (!name) return;
            var idx = selIl.selectedIndex - 1;
            if (idx < 0 || !rows[idx]) return;
            var j = findIlceIndex(rows[idx].ilceler, name);
            if (j < 0) return;
            selIlce.selectedIndex = j + 1;
        }

        function setAdres(adres) {
            if (adresInput) adresInput.value = adres || '';
        }

        function applyNominatimAddress(addr) {
            if (!addr) return;
            var ilGuess = addr.state || addr.province || addr.region || '';
            var ilceGuess = addr.county || addr.city_district || addr.town || addr.city || addr.suburb || addr.village || '';
            if (ilGuess && selectIlByName(ilGuess)) {
                if (ilceGuess) selectIlceByName(ilceGuess);
                setHint('Adres bilgisine göre il/ilçe güncellendi; gerekirse listeden düzeltin.');
            }
        }

        function scheduleReverse(lat, lng) {
            clearTimeout(reverseTimer);
            reverseTimer = setTimeout(function () {
                var url = 'https://nominatim.openstreetmap.org/reverse?format=jsonv2&lat=' + encodeURIComponent(lat) + '&lon=' + encodeURIComponent(lng) + '&accept-language=tr';
                fetch(url, { headers: { Accept: 'application/json' } })
                    .then(function (r) { return r.json(); })
                    .then(function (data) {
                        if (data && data.address) applyNominatimAddress(data.address);
                    })
                    .catch(function () { });
            }, 700);
        }

        function moveMarker(lat, lng, doReverse) {
            if (!marker || !map) return;
            marker.setLatLng([lat, lng]);
            setHidden(lat, lng);
            if (doReverse) scheduleReverse(lat, lng);
        }

        function applySavedLocation() {
            if (!defaultLocation || !defaultLocation.sehir) return;
            if (selectIlByName(defaultLocation.sehir)) {
                if (defaultLocation.ilce) {
                    selectIlceByName(defaultLocation.ilce);
                }
            }
            setAdres(defaultLocation.adres || '');
            if (defaultLocation.enlem != null && defaultLocation.boylam != null && !isNaN(defaultLocation.enlem) && !isNaN(defaultLocation.boylam)) {
                setHidden(defaultLocation.enlem, defaultLocation.boylam);
                if (map && marker) {
                    map.setView([defaultLocation.enlem, defaultLocation.boylam], 14);
                    marker.setLatLng([defaultLocation.enlem, defaultLocation.boylam]);
                }
            }
            setHint('Hazır kurum konumu uygulandı.');
        }

        function initMap() {
            var defLat = 39.0, defLng = 35.0, z = 6;
            var rawLat = String(hLat.value || '').replace(',', '.');
            var rawLng = String(hLng.value || '').replace(',', '.');
            var il = parseFloat(rawLat, 10);
            var ig = parseFloat(rawLng, 10);
            if (!isNaN(il) && !isNaN(ig)) {
                defLat = il;
                defLng = ig;
                z = 14;
            }
            map = L.map(mapEl, { scrollWheelZoom: true }).setView([defLat, defLng], z);
            window.__kurumKonumLeafletMap = map;
            L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
                maxZoom: 19,
                attribution: '&copy; OpenStreetMap'
            }).addTo(map);
            marker = L.marker([defLat, defLng], { draggable: true }).addTo(map);
            map.on('click', function (e) {
                moveMarker(e.latlng.lat, e.latlng.lng, true);
            });
            marker.on('dragend', function () {
                var p = marker.getLatLng();
                moveMarker(p.lat, p.lng, true);
            });
            setTimeout(function () { map.invalidateSize(); }, 300);
            setTimeout(function () { map.invalidateSize(); }, 800);
        }

        function nominatimSearch(query, cb) {
            var url = 'https://nominatim.openstreetmap.org/search?format=jsonv2&limit=1&q=' + encodeURIComponent(query);
            fetch(url, { headers: { Accept: 'application/json' } })
                .then(function (r) { return r.json(); })
                .then(function (arr) {
                    if (arr && arr[0] && arr[0].lat && arr[0].lon) {
                        cb(parseFloat(arr[0].lat, 10), parseFloat(arr[0].lon, 10));
                    }
                })
                .catch(function () { });
        }

        selIl.addEventListener('change', function () {
            var idx = selIl.selectedIndex - 1;
            fillIlceler(idx);
            if (idx >= 0 && rows[idx]) {
                var ilAd = rows[idx].il_adi;
                nominatimSearch(ilAd + ', Turkey', function (lat, lng) {
                    if (map && marker) {
                        map.setView([lat, lng], 9);
                        marker.setLatLng([lat, lng]);
                        setHidden(lat, lng);
                    }
                });
            }
        });

        selIlce.addEventListener('change', function () {
            var idx = selIl.selectedIndex - 1;
            if (idx < 0 || !rows[idx]) return;
            var ilAd = rows[idx].il_adi;
            var ilce = selIlce.value;
            if (!ilce) return;
            nominatimSearch(ilce + ', ' + ilAd + ', Turkey', function (lat, lng) {
                if (map && marker) {
                    map.setView([lat, lng], 12);
                    marker.setLatLng([lat, lng]);
                    setHidden(lat, lng);
                }
            });
        });

        if (btnGeo) {
            btnGeo.addEventListener('click', function () {
                if (!navigator.geolocation) {
                    setHint('Tarayıcı konum desteklemiyor.');
                    return;
                }
                setHint('Konum isteniyor…');
                navigator.geolocation.getCurrentPosition(
                    function (pos) {
                        var lat = pos.coords.latitude, lng = pos.coords.longitude;
                        if (map && marker) {
                            map.setView([lat, lng], 14);
                            marker.setLatLng([lat, lng]);
                        }
                        setHidden(lat, lng);
                        scheduleReverse(lat, lng);
                        setHint('Konumunuz haritaya işlendi.');
                    },
                    function () {
                        setHint('Konum izni verilmedi veya alınamadı.');
                    },
                    { enableHighAccuracy: true, timeout: 15000 }
                );
            });
        }

        if (btnApplyDefault) {
            btnApplyDefault.addEventListener('click', function () {
                applySavedLocation();
            });
        }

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
                selIl.innerHTML = '';
                selIl.appendChild(new Option('İl seçin', ''));
                rows.forEach(function (x) {
                    selIl.appendChild(new Option(x.il_adi, x.il_adi));
                });

                var initIl = opts.initialIl || '';
                var initIlce = opts.initialIlce || '';
                if (initIl && selectIlByName(initIl)) {
                    if (initIlce) selectIlceByName(initIlce);
                } else {
                    fillIlceler(-1);
                }

                if (mapOk) {
                    initMap();
                } else {
                    setHint('Harita (Leaflet) yüklenemedi; il ve ilçe yine de seçilebilir. Tarayıcı veya güvenlik duvarı CDN’i engelliyor olabilir.');
                }
            })
            .catch(function () {
                selIl.innerHTML = '';
                selIl.appendChild(new Option('Liste yüklenemedi', ''));
                setHint('İl/ilçe dosyası açılamadı. /Content/data/tr-il-ilce.json yolunu ve ağı kontrol edin.');
            });
    };
}(window, document));
