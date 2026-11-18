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
