// guest: My Stay page (Live Service Tracker + change time / cancel pop-ups)
// needs order.js first (markSlots greys out the full times)
// the guest tabs (guesttabs.js) can open My Stay without a reload, so the page part is set up in initMyStay()
document.addEventListener("DOMContentLoaded", function () {

    // ---------- live tracker ----------

    // reload only the tracker part every 15 seconds (not the whole page)
    var tracker = $();
    var refreshTimer = null;   // the 15-second timer (null = not running)
    var stopped = false;       // true once the guest is signed out, then it never starts again

    function refreshTracker() {
        // another tab was opened: My Stay is gone, stop asking
        if (!tracker.length || !document.body.contains(tracker[0])) {
            stopTimer();
            return;
        }

        // don't reload while a pop-up is open, the buttons inside would change under the guest
        if ($(".guest-modal.show").length) {
            return;
        }

        $.get(tracker.data("url"), function (html) {
            // signed out in another tab: the server sends the sign-in page instead of the tracker,
            // so stop refreshing for good and keep the last tracker on the page
            if (html.indexOf("track-section") === -1) {
                stopped = true;
                stopTimer();
                return;
            }

            tracker.html(html);
            pageAll();
        });
        // if the request fails (e.g. no connection), the old tracker just stays on the page
    }

    // start the 15-second timer (only if it isn't running already)
    function startTimer() {
        if (refreshTimer === null && !stopped) {
            refreshTimer = setInterval(refreshTracker, 15000);
        }
    }

    // stop the timer
    function stopTimer() {
        if (refreshTimer !== null) {
            clearInterval(refreshTimer);
            refreshTimer = null;
        }
    }

    // the guest switches to another browser tab or minimises the browser: stop asking the server,
    // nobody is looking and every refresh uses the site's daily data limit.
    // when they come back: update once straight away, then carry on every 15 seconds
    document.addEventListener("visibilitychange", function () {
        if (document.hidden) {
            stopTimer();
        }
        else if (!stopped && tracker.length && document.body.contains(tracker[0])) {
            refreshTracker();
            startTimer();
        }
    });

    // ---------- Service orders | Problems (sub-tabs) ----------

    // only one list shows (CSS hides the other by #tracker data-sub), the address keeps ?view= for refresh
    $(document).on("click", "#staySubTabs [data-sub]", function (e) {
        e.preventDefault();
        var sub = $(this).data("sub");

        $("#staySubTabs [data-sub]").removeClass("active");
        $(this).addClass("active");
        $("#tracker").attr("data-sub", sub);

        history.replaceState(history.state, "", "/Order/MyStay" + (sub === "problems" ? "?view=problems" : ""));
    });

    // ---------- pages of 5 (service orders, problems) ----------

    // the tracker shows every card; this hides all but 5 and adds "Previous 1 2 3 Next"
    // the page number is kept, so the 15-second refresh doesn't jump back to page 1
    var perPage = 5;
    var pages = {};          // "orders": 2

    function pageSection(section) {
        var id = section.attr("id");
        var cards = section.find(".track-card");
        var total = cards.length;
        var count = Math.ceil(total / perPage);

        section.find(".pager").remove();
        if (count <= 1) {
            cards.show();
            return;
        }

        var page = Math.min(pages[id] || 1, count);
        pages[id] = page;

        cards.each(function (i) {
            $(this).toggle(i >= (page - 1) * perPage && i < page * perPage);
        });

        // "Showing 6–10 of 12 · Previous 1 2 3 Next"
        var from = (page - 1) * perPage + 1;
        var to = Math.min(page * perPage, total);
        var html = '<div class="pager"><span class="pager-info">' + from + "–" + to + " / " + total + "</span>";
        html += '<button type="button" data-page="' + (page - 1) + '"' + (page === 1 ? " disabled" : "") + '><i class="bx bx-chevron-left"></i></button>';
        for (var p = 1; p <= count; p++) {
            html += '<button type="button" data-page="' + p + '" class="' + (p === page ? "active" : "") + '">' + p + "</button>";
        }
        html += '<button type="button" data-page="' + (page + 1) + '"' + (page === count ? " disabled" : "") + '><i class="bx bx-chevron-right"></i></button>';
        html += "</div>";

        section.append(html);
    }

    function pageAll() {
        $(".track-section").each(function () {
            pageSection($(this));
        });
    }

    $(document).on("click", ".track-section .pager button", function () {
        var section = $(this).closest(".track-section");
        pages[section.attr("id")] = parseInt($(this).data("page"));
        pageSection(section);

        // back to the top of that list
        section[0].scrollIntoView({ block: "start" });
    });

    // ---------- set up the page (first load, or opened from the guest tabs) ----------

    function initMyStay() {
        stopTimer();
        tracker = $("#tracker");

        if (tracker.length) {
            pageAll();

            // a page opened in a background tab waits until the guest looks at it
            if (!document.hidden && !stopped) {
                startTimer();
            }
        }
    }

    initMyStay();
    $(document).on("guestpane:loaded", initMyStay);

    // ---------- pop-ups ----------

    function openModal(id) {
        $(id).addClass("show");
    }

    // X button or Back button
    $(document).on("click", ".guest-modal-close", function () {
        $(this).closest(".guest-modal").removeClass("show");
    });

    // click on the dark area outside the box
    $(document).on("click", ".guest-modal", function (e) {
        if (e.target === this) {
            $(this).removeClass("show");
        }
    });

    // Esc closes any open pop-up
    $(document).on("keydown", function (e) {
        if (e.key === "Escape") {
            $(".guest-modal.show").removeClass("show");
        }
    });

    // ---------- change time ----------

    // ask which times are free on the chosen date for this order (the order itself is not counted)
    function loadChangeSlots(keepSlot) {
        var select = $("#changeSlot");

        $.get(select.data("url"), {
            orderId: $("#changeId").val(),
            date: $("#changeDate").val()
        }, function (slots) {
            markSlots(select, slots, $("#changeHint"));

            // the order's own time stays selected when it is still free
            if (keepSlot && !select.find("option[value='" + keepSlot + "']").prop("disabled")) {
                select.val(keepSlot);
            }
        });
    }

    // copy the order's details into the pop-up
    $(document).on("click", ".change-btn", function () {
        var btn = $(this);

        $("#changeId").val(btn.data("id"));
        $("#changeVersion").val(btn.data("version"));
        $("#changeOrder").text(btn.data("order"));
        $("#changeNow").text(btn.data("now"));

        // only days inside the stay can be picked
        $("#changeDate").attr("min", btn.data("min"));
        $("#changeDate").attr("max", btn.data("max"));
        $("#changeDate").val(btn.data("date"));
        $("#changeSlot").val("");

        loadChangeSlots(btn.data("slot"));
        openModal("#changeModal");
    });

    $(document).on("change", "#changeDate", function () {
        loadChangeSlots(null);
    });

    // ---------- cancel ----------

    // show if the guest gets the money back (the sentences come from the page, already translated)
    $(document).on("click", ".cancel-order-btn", function () {
        var btn = $(this);
        var refund = btn.data("refund");
        var text = $("#cancelRefund");

        $("#cancelOrderId").val(btn.data("id"));
        $("#cancelOrderVersion").val(btn.data("version"));
        $("#cancelOrderNo").text(btn.data("order"));

        if (refund) {
            text.text(text.data("yes").replace("{0}", refund));
        }
        else {
            text.text(text.data("no"));
        }

        openModal("#cancelOrderModal");
    });

});
