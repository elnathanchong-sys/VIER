(function () {
    var STORAGE_KEY = "vier-theme";
    var DEFAULT_THEME = "light";

    function getStoredTheme() {
        try {
            var theme = localStorage.getItem(STORAGE_KEY);
            return theme === "dark" || theme === "light" ? theme : DEFAULT_THEME;
        } catch (e) {
            return DEFAULT_THEME;
        }
    }

    function setStoredTheme(theme) {
        try {
            localStorage.setItem(STORAGE_KEY, theme);
        } catch (e) {
            // Storage blocked
        }
    }

    function updateToggleUI(theme) {
        document.querySelectorAll(".theme-toggle").forEach(function (btn) {
            var icon = btn.querySelector("i");
            var label = btn.querySelector(".theme-toggle-label");
            if (icon) {
                // Show the mode you will switch TO
                icon.className = theme === "dark" ? "bx bx-sun" : "bx bx-moon";
            }
            if (label) {
                label.textContent = theme === "dark" ? "Light mode" : "Dark mode";
            }
            btn.setAttribute("aria-label", theme === "dark" ? "Switch to light mode" : "Switch to dark mode");
            btn.setAttribute("aria-pressed", theme === "dark" ? "true" : "false");
        });
    }

    function applyTheme(theme) {
        if (theme === "dark") {
            document.documentElement.setAttribute("data-theme", "dark");
        } else {
            document.documentElement.removeAttribute("data-theme");
        }
        updateToggleUI(theme);
    }

    function setTheme(theme) {
        setStoredTheme(theme);
        applyTheme(theme);
    }

    function toggleTheme() {
        setTheme(getStoredTheme() === "dark" ? "light" : "dark");
    }

    // Apply straight away so the page does not flash the wrong colours
    applyTheme(getStoredTheme());

    document.addEventListener("DOMContentLoaded", function () {
        applyTheme(getStoredTheme());
        document.querySelectorAll(".theme-toggle").forEach(function (btn) {
            btn.addEventListener("click", function (e) {
                e.preventDefault();
                toggleTheme();
            });
        });
    });

    window.VierTheme = {
        get: getStoredTheme,
        set: setTheme,
        toggle: toggleTheme
    };
})();
