// loading screen ("Vier ... processing") for slow actions
// any <form data-loading> or <a data-loading> shows it; the next page hides it again
document.addEventListener("DOMContentLoaded", function () {

    var loader = $("#loader");

    function show() {
        loader.addClass("show");
    }

    // forms: only when the browser's own checks (required, min, max) pass
    // the short wait lets other submit handlers cancel first (e.g. "are you sure?")
    $(document).on("submit", "form[data-loading]", function (e) {
        if (this.checkValidity && !this.checkValidity()) {
            return;
        }
        setTimeout(function () {
            if (!e.isDefaultPrevented()) {
                show();
            }
        }, 0);
    });

    // links, e.g. the booking step "Continue" buttons
    $(document).on("click", "a[data-loading]", function (e) {
        // new tab / window: nothing to wait for here
        if (e.ctrlKey || e.metaKey || e.shiftKey) {
            return;
        }
        show();
    });

    // ---------- stay in the same place after a form ----------

    // <form data-keep-scroll>: remember how far down the page was, and go back there
    // when the same page opens again (e.g. "Add to stay" on the extras list)
    $(document).on("submit", "form[data-keep-scroll]", function () {
        sessionStorage.setItem("keepScroll", location.pathname + "|" + window.scrollY);
    });

    var saved = sessionStorage.getItem("keepScroll");
    if (saved) {
        sessionStorage.removeItem("keepScroll");
        var parts = saved.split("|");

        // only on the same page (an error page with another address keeps its own place)
        if (parts[0] === location.pathname) {
            window.scrollTo(0, parseInt(parts[1]) || 0);
        }
    }

    // back button: browsers may show the old page from memory with the loader still on
    window.addEventListener("pageshow", function () {
        loader.removeClass("show");
    });
});
