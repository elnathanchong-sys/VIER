// guest tabs: My bookings · My Stay · Order a service · Report a problem · Stay info
// a tab loads its page in the background and swaps only the part under the tabs (no full reload),
// the address bar changes too, so Back / Forward and refresh still work
document.addEventListener("DOMContentLoaded", function () {

    // only on the five tab pages (they load every script and style the others need)
    if (!$("#guestPane[data-hub]").length) {
        return;
    }

    history.replaceState({ hub: true }, "", location.href);

    function showTab(key) {
        $("#guestTabs a").removeClass("active");
        $("#guestTabs a[data-tab='" + key + "']").addClass("active");
    }

    function load(url, push) {
        var pane = $("#guestPane");
        pane.addClass("loading");

        $.get(url)
            .done(function (html) {
                var page = new DOMParser().parseFromString(html, "text/html");
                var next = page.getElementById("guestPane");

                // signed out or a page outside the tabs: just open it normally
                if (!next || !next.hasAttribute("data-hub")) {
                    location.href = url;
                    return;
                }

                pane.replaceWith(document.adoptNode(next));
                document.title = page.title;
                showTab(next.getAttribute("data-tab"));

                // a message from the server (e.g. "Done") is shown like on a normal page load
                var toasts = page.querySelector(".toast-area");
                if (toasts) {
                    $(".toast-area").remove();
                    document.body.appendChild(document.adoptNode(toasts));
                }

                if (push) {
                    history.pushState({ hub: true }, "", url);
                }

                // the tabs stay in view, the new page starts at its top
                var top = $("#guestTabs").offset().top - 20;
                if ($(window).scrollTop() > top) {
                    window.scrollTo(0, top);
                }

                // order.js / mystay.js set up the new page (timers, totals, free times...)
                $(document).trigger("guestpane:loaded");
            })
            .fail(function () {
                location.href = url;
            });
    }

    // the five tab pages (links to them inside the page also switch without a reload,
    // e.g. "Order a service" on My Stay or Now / Upcoming on My bookings)
    var tabPaths = $("#guestTabs a").map(function () { return this.pathname.toLowerCase(); }).get();

    $(document).on("click", "#guestTabs a, #guestPane a", function (e) {
        // new tab / window: let the browser do it
        if (e.ctrlKey || e.metaKey || e.shiftKey || e.which === 2 || this.target) {
            return;
        }

        // other pages (booking details, receipt...) open normally
        if (this.host !== location.host || tabPaths.indexOf(this.pathname.toLowerCase()) === -1 || $(this).is("[data-sub]")) {
            return;
        }

        e.preventDefault();
        var url = $(this).attr("href");
        if (url !== location.pathname + location.search) {
            load(url, true);
        }
    });

    // Back / Forward
    window.addEventListener("popstate", function (e) {
        if (e.state && e.state.hub) {
            load(location.pathname + location.search, false);
        }
    });
});
