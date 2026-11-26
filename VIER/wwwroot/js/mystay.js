// guest: My Stay page (Live Service Tracker + change time / cancel pop-ups)
// needs order.js first (markSlots greys out the full times)
document.addEventListener("DOMContentLoaded", function () {

    // ---------- live tracker ----------

    // reload only the tracker part every 15 seconds (not the whole page)
    var tracker = $("#tracker");

    function refreshTracker() {
        // don't reload while a pop-up is open, the buttons inside would change under the guest
        if ($(".guest-modal.show").length) {
            return;
        }

        $.get(tracker.data("url"), function (html) {
            // signed out in another tab: the server sends the sign-in page instead of the tracker,
            // so stop refreshing and keep the last tracker on the page
            if (html.indexOf("track-section") === -1) {
                clearInterval(refreshTimer);
                return;
            }

            tracker.html(html);
        });
        // if the request fails (e.g. no connection), the old tracker just stays on the page
    }

    var refreshTimer = null;
    if (tracker.length) {
        refreshTimer = setInterval(refreshTracker, 15000);
    }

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
