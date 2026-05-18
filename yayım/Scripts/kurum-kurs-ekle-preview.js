/**
 * Kurum Kurs Ekle sayfası: canlı önizleme ve kategori etiketleri.
 * Harici dosyada tutulur; CSP (Content Security Policy) inline script / eval kısıtlamalarına takılmaması için.
 */
(function () {
    "use strict";

    var MAX_FILE_SIZE = 5 * 1024 * 1024;

    var adEl = document.getElementById("previewAd");
    var kisaEl = document.getElementById("previewKisa");
    var fiyatEl = document.getElementById("previewFiyat");
    var kapakImg = document.getElementById("previewKapakImg");
    var kapakPlaceholder = document.getElementById("previewKapakPlaceholder");
    var previewBadge = document.getElementById("previewBadge");

    function updateCardPreview() {
        var ad = document.getElementById("ad");
        var kisa = document.getElementById("kisaAciklama");
        var fiyat = document.getElementById("fiyat");
        if (adEl && ad) adEl.textContent = ad.value || "Kurs adı";
        if (kisaEl && kisa) kisaEl.textContent = kisa.value || "Kısa açıklama";
        if (fiyatEl && fiyat) {
            var v = parseFloat(fiyat.value, 10);
            fiyatEl.textContent = isNaN(v) ? "₺0" : "₺" + (Math.round(v * 100) / 100);
        }
        var onlineRadios = document.querySelectorAll('input[name="online"]');
        if (previewBadge && onlineRadios.length) {
            var onlineVal = false;
            for (var o = 0; o < onlineRadios.length; o++) {
                if (onlineRadios[o].checked) {
                    onlineVal = onlineRadios[o].value === "true";
                    break;
                }
            }
            previewBadge.textContent = onlineVal ? "Online" : "Örgün";
            previewBadge.className = "badge mb-2 " + (onlineVal ? "badge-online" : "badge bg-secondary");
        }
    }

    function updateKategoriEtiketleri() {
        var container = document.getElementById("kategoriEtiketleri");
        if (!container) return;
        var chks = document.querySelectorAll('input[name="kategoriIds"]:checked');
        var seen = {};
        container.innerHTML = "";
        for (var i = 0; i < chks.length; i++) {
            var ad = chks[i].getAttribute("data-kategori-ad") || "";
            if (!ad) {
                var label = document.querySelector('label[for="' + chks[i].id + '"]');
                ad = label ? label.textContent.replace(/\s*\(üst\)\s*$/, "") : "Kategori";
            }
            if (seen[ad]) continue;
            seen[ad] = true;
            var span = document.createElement("span");
            span.className = "kategori-etiket";
            span.textContent = ad;
            container.appendChild(span);
        }
    }

    function updateKategoriSayisi() {
        var chks = document.querySelectorAll('input[name="kategoriIds"]:checked');
        var txt = document.getElementById("kategoriToggleText");
        var sayi = document.getElementById("kategoriSecimSayisi");
        if (chks.length) {
            if (txt) txt.textContent = "Kategorileri düzenle";
            if (sayi) sayi.textContent = chks.length + " seçildi";
        } else {
            if (txt) txt.textContent = "Kategorileri seçmek için tıklayın";
            if (sayi) sayi.textContent = "";
        }
        updateKategoriEtiketleri();
    }

    function syncParentCategories() {
        var checked = document.querySelectorAll('input[name="kategoriIds"]:checked');
        var requiredParents = {};
        for (var i = 0; i < checked.length; i++) {
            var parentId = checked[i].getAttribute("data-parent-id");
            var parentName = checked[i].getAttribute("data-parent-name");
            if (parentId) {
                requiredParents[parentId] = parentName || "";
            }
        }

        var existingParents = document.querySelectorAll('input[name="kategoriIds"][data-generated-parent="true"]');
        for (var j = 0; j < existingParents.length; j++) {
            if (existingParents[j].parentNode) {
                existingParents[j].parentNode.removeChild(existingParents[j]);
            }
        }

        var firstCheckbox = document.querySelector('input[name="kategoriIds"]');
        if (!firstCheckbox || !firstCheckbox.form) return;

        for (var parentKey in requiredParents) {
            if (!requiredParents.hasOwnProperty(parentKey)) continue;
            var hidden = document.createElement("input");
            hidden.type = "hidden";
            hidden.name = "kategoriIds";
            hidden.value = parentKey;
            hidden.setAttribute("data-generated-parent", "true");
            firstCheckbox.form.appendChild(hidden);
        }
    }

    var ids = ["ad", "kisaAciklama", "fiyat"];
    for (var i = 0; i < ids.length; i++) {
        var el = document.getElementById(ids[i]);
        if (el) {
            el.addEventListener("input", updateCardPreview);
            el.addEventListener("change", updateCardPreview);
        }
    }
    var onlineRadios = document.querySelectorAll('input[name="online"]');
    for (var j = 0; j < onlineRadios.length; j++) {
        onlineRadios[j].addEventListener("change", updateCardPreview);
    }
    updateCardPreview();

    if (typeof window.kurumKursEkleInitialKapak === "string" && window.kurumKursEkleInitialKapak.length) {
        if (kapakImg) {
            kapakImg.src = window.kurumKursEkleInitialKapak;
            kapakImg.style.display = "block";
        }
        if (kapakPlaceholder) kapakPlaceholder.style.display = "none";
    }

    var kategoriChks = document.querySelectorAll('input[name="kategoriIds"]');
    for (var k = 0; k < kategoriChks.length; k++) {
        kategoriChks[k].addEventListener("change", function () {
            syncParentCategories();
            updateKategoriSayisi();
        });
    }
    syncParentCategories();
    updateKategoriSayisi();

    var kategoriCollapse = document.getElementById("kategoriCollapse");
    if (kategoriCollapse) {
        kategoriCollapse.addEventListener("show.bs.collapse", updateKategoriSayisi);
        kategoriCollapse.addEventListener("shown.bs.collapse", updateKategoriSayisi);
    }

    function readKapak(input) {
        if (!input || !input.files || !input.files[0]) return;
        var r = new FileReader();
        r.onload = function (e) {
            if (kapakImg) {
                kapakImg.src = e.target.result;
                kapakImg.style.display = "block";
            }
            if (kapakPlaceholder) kapakPlaceholder.style.display = "none";
        };
        r.readAsDataURL(input.files[0]);
    }

    var kapakInput = document.getElementById("kapakGorsel");
    if (kapakInput) {
        kapakInput.addEventListener("change", function () {
            readKapak(this);
        });
    }

    function setUploadError(input, message) {
        var globalError = document.getElementById("dosyaYuklemeHataAlani");
        var localError = document.querySelector('[data-upload-error-for="' + input.id + '"]');
        if (localError) {
            localError.textContent = message || "";
            localError.classList.toggle("show", !!message);
        }
        if (globalError) {
            if (message) {
                globalError.textContent = message;
                globalError.classList.remove("d-none");
            } else {
                var anyVisible = document.querySelector(".upload-error.show");
                if (!anyVisible) {
                    globalError.textContent = "";
                    globalError.classList.add("d-none");
                }
            }
        }
    }

    function validateUploadInput(input) {
        if (!input || !input.files || !input.files.length) {
            setUploadError(input, "");
            return true;
        }
        var max = parseInt(input.getAttribute("data-max-file-size") || MAX_FILE_SIZE, 10);
        var file = input.files[0];
        if (file.size > max) {
            input.value = "";
            setUploadError(input, "Secilen dosya 5 MB sinirini asiyor. Lutfen daha kucuk bir gorsel secin.");
            return false;
        }
        setUploadError(input, "");
        return true;
    }

    var uploadInputs = document.querySelectorAll('input[type="file"][data-max-file-size]');
    for (var u = 0; u < uploadInputs.length; u++) {
        uploadInputs[u].addEventListener("change", function () {
            validateUploadInput(this);
        });
    }

    function readGaleri(input, thumbId, wrapId) {
        var thumb = document.getElementById(thumbId);
        var wrap = document.getElementById(wrapId);
        if (!thumb || !wrap) return;
        if (!input.files || !input.files[0]) {
            thumb.src = "";
            thumb.style.display = "none";
            wrap.classList.remove("has-img");
            return;
        }
        var reader = new FileReader();
        reader.onload = function (e) {
            thumb.src = e.target.result;
            thumb.style.display = "block";
            wrap.classList.add("has-img");
        };
        reader.readAsDataURL(input.files[0]);
    }

    for (var n = 1; n <= 5; n++) {
        (function (num) {
            var inp = document.getElementById("gorsel" + num);
            if (inp) {
                inp.addEventListener("change", function () {
                    readGaleri(this, "galeriThumb" + num, "galeriWrap" + num);
                });
            }
        })(n);
    }
})();
