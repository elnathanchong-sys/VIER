// header dropdowns (language, currency, user menu)
document.addEventListener("DOMContentLoaded", function () {

    const buttons = document.querySelectorAll(".dropdown-btn");

    buttons.forEach(function (btn) {
        btn.addEventListener("click", function (e) {
            e.stopPropagation();

            // the menu is the div right after the button
            const menu = btn.nextElementSibling;
            const isOpen = menu.classList.contains("show");

            // only one dropdown open at a time
            closeAllDropdowns();

            if (!isOpen) {
                menu.classList.add("show");
            }
        });
    });

    // click anywhere else on the page to close
    document.addEventListener("click", function (e) {
        if (!e.target.closest(".dropdown-menu")) {
            closeAllDropdowns();
        }
    });

    // language / currency: the page reloads after the change,
    // so remember where the user was and scroll back there (instead of jumping to the top)
    document.querySelectorAll("form.keep-scroll").forEach(function (form) {
        form.addEventListener("submit", function () {
            sessionStorage.setItem("vier-scroll", window.scrollY);
        });
    });

    const savedScroll = sessionStorage.getItem("vier-scroll");
    if (savedScroll !== null) {
        sessionStorage.removeItem("vier-scroll");
        window.scrollTo({ top: parseInt(savedScroll), behavior: "instant" });
    }

    // esc key also closes it
    document.addEventListener("keydown", function (e) {
        if (e.key === "Escape") {
            closeAllDropdowns();
        }
    });
});

function closeAllDropdowns() {
    document.querySelectorAll(".dropdown-menu.show").forEach(function (menu) {
        menu.classList.remove("show");
    });
}
