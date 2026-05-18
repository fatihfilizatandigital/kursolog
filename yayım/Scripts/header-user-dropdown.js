(function () {
    var btn = document.getElementById("header-user-dropdown-btn");
    var menu = document.getElementById("header-user-dropdown-menu");
    if (!btn || !menu) return;

    var mq = window.matchMedia("(max-width: 991.98px)");

    function clearMobilePosition() {
        menu.style.removeProperty("position");
        menu.style.removeProperty("top");
        menu.style.removeProperty("right");
        menu.style.removeProperty("left");
        menu.style.removeProperty("bottom");
        menu.style.removeProperty("width");
        menu.style.removeProperty("max-height");
        menu.style.removeProperty("overflow-y");
        menu.style.removeProperty("z-index");
        menu.style.removeProperty("margin");
        menu.style.removeProperty("transform");
    }

    function placeMobileMenu() {
        if (!mq.matches || !menu.classList.contains("show")) return;
        var r = btn.getBoundingClientRect();
        var margin = 8;
        var maxW = Math.min(280, window.innerWidth - margin * 2);
        var right = Math.max(margin, window.innerWidth - r.right);
        if (right + maxW > window.innerWidth - margin) {
            right = margin;
        }
        menu.style.position = "fixed";
        menu.style.left = "auto";
        menu.style.right = right + "px";
        menu.style.top = (r.bottom + margin) + "px";
        menu.style.bottom = "auto";
        menu.style.width = maxW + "px";
        menu.style.maxHeight = Math.max(120, window.innerHeight - r.bottom - margin * 2) + "px";
        menu.style.overflowY = "auto";
        menu.style.zIndex = "1060";
        menu.style.margin = "0";
        menu.style.transform = "none";
    }

    function detachGlobalListeners() {
        document.removeEventListener("click", closeMenu);
        window.removeEventListener("resize", onResizeOrMq);
        window.removeEventListener("scroll", placeMobileMenu, true);
    }

    function closeMenu() {
        menu.classList.remove("show");
        btn.setAttribute("aria-expanded", "false");
        detachGlobalListeners();
        clearMobilePosition();
    }

    function onResizeOrMq() {
        if (!menu.classList.contains("show")) return;
        if (mq.matches) placeMobileMenu();
        else clearMobilePosition();
    }

    btn.addEventListener("click", function (e) {
        e.preventDefault();
        e.stopPropagation();
        var isOpen = menu.classList.contains("show");
        if (isOpen) {
            closeMenu();
        } else {
            menu.classList.add("show");
            btn.setAttribute("aria-expanded", "true");
            if (mq.matches) {
                placeMobileMenu();
                window.addEventListener("resize", onResizeOrMq);
                window.addEventListener("scroll", placeMobileMenu, true);
            }
            setTimeout(function () {
                document.addEventListener("click", closeMenu);
            }, 0);
        }
    });

    if (typeof mq.addEventListener === "function") {
        mq.addEventListener("change", onResizeOrMq);
    } else if (typeof mq.addListener === "function") {
        mq.addListener(onResizeOrMq);
    }
})();

