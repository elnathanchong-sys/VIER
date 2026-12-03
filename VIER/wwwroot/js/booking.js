// guest: booking steps - two-month calendar (step 1), room cards (step 2), extras forms (step 3)
document.addEventListener("DOMContentLoaded", function () {

    // ===================== step 1: calendar =====================

    var calendar = $("#calendar");

    if (calendar.length) {
        var today = calendar.data("today");          // "2026-12-02"
        var last = calendar.data("last");            // 1 year ahead
        var sameDayOpen = calendar.data("same-day") === "yes";
        var maxNights = parseInt(calendar.data("max-nights")) || 30;

        var checkIn = $("#checkIn").val() || "";
        var checkOut = $("#checkOut").val() || "";
        var soldOut = {};                            // "2026-12-24": true
        var loadedFrom = {};                         // months already asked from the server

        // first month shown: the arrival month, or this month
        var view = toDate(checkIn || today);
        view.setDate(1);

        // month / weekday names come from the page, in the chosen language (English if missing)
        var monthNames = (calendar.data("months") || "January,February,March,April,May,June,July,August,September,October,November,December").split(",");
        var weekNames = (calendar.data("weekdays") || "Mo,Tu,We,Th,Fr,Sa,Su").split(",");
        var dayNames = (calendar.data("weekdays-mid") || "Mon,Tue,Wed,Thu,Fri,Sat,Sun").split(",");

        // "2026-12-02" <-> Date (noon, so time zones never move the day)
        function toDate(text) {
            var p = text.split("-");
            return new Date(parseInt(p[0]), parseInt(p[1]) - 1, parseInt(p[2]), 12);
        }

        function toText(d) {
            return d.getFullYear() + "-" + String(d.getMonth() + 1).padStart(2, "0") + "-" + String(d.getDate()).padStart(2, "0");
        }

        function addDays(text, n) {
            var d = toDate(text);
            d.setDate(d.getDate() + n);
            return toText(d);
        }

        function nightsBetween(a, b) {
            return Math.round((toDate(b) - toDate(a)) / 86400000);
        }

        // "Wed 2 Dec 2026"
        function nice(text) {
            var d = toDate(text);
            // weekNames start on Monday, getDay() starts on Sunday
            return dayNames[(d.getDay() + 6) % 7] + " " + d.getDate() + " " + monthNames[d.getMonth()].substring(0, 3) + " " + d.getFullYear();
        }

        // can the guest arrive on this day?
        function canArrive(text) {
            if (text < today || text > last || soldOut[text]) {
                return false;
            }
            // same-day booking closes at 3:00 pm
            return text !== today || sameDayOpen;
        }

        // can the guest leave on this day? (every night in between must have a free room)
        function canLeave(text) {
            if (!checkIn || text <= checkIn) {
                return false;
            }
            if (nightsBetween(checkIn, text) > maxNights) {
                return false;
            }
            for (var d = checkIn; d < text; d = addDays(d, 1)) {
                if (soldOut[d]) {
                    return false;
                }
            }
            return true;
        }

        // sold-out days come from the server, 2 months at a time
        function loadSoldOut() {
            var from = toText(view);
            if (loadedFrom[from]) {
                draw();
                return;
            }
            $.getJSON("/Booking/SoldOut", { from: from }, function (days) {
                loadedFrom[from] = true;
                days.forEach(function (d) {
                    soldOut[d] = true;
                });
                draw();
            });
        }

        // one month as a table of day buttons
        function month(first) {
            var html = '<div class="bk-cal-month"><h3>' + monthNames[first.getMonth()] + " " + first.getFullYear() + "</h3>";
            html += '<div class="bk-cal-grid">';

            weekNames.forEach(function (w) {
                html += '<span class="bk-cal-week">' + w + "</span>";
            });

            // empty cells before the 1st (Monday first)
            var blanks = (first.getDay() + 6) % 7;
            for (var i = 0; i < blanks; i++) {
                html += "<span></span>";
            }

            var d = new Date(first);
            while (d.getMonth() === first.getMonth()) {
                var text = toText(d);
                var css = [];

                // waiting for the departure: only valid departure days can be clicked
                var choosingOut = checkIn && !checkOut;
                var clickable = choosingOut ? (canLeave(text) || canArrive(text)) : canArrive(text);

                if (soldOut[text]) css.push("sold");
                if (text < today || text > last) css.push("past");
                if (text === checkIn) css.push("start");
                if (text === checkOut) css.push("end");
                if (checkIn && checkOut && text > checkIn && text < checkOut) css.push("between");
                if (choosingOut && canLeave(text)) css.push("can-leave");

                html += '<button type="button" class="bk-day ' + css.join(" ") + '" data-day="' + text + '"' +
                    (clickable ? "" : " disabled") + ">" + d.getDate() + "</button>";

                d.setDate(d.getDate() + 1);
            }

            return html + "</div></div>";
        }

        function draw() {
            var second = new Date(view);
            second.setMonth(second.getMonth() + 1);

            $("#calMonths").html(month(view) + month(second));

            // no going back before this month or past the last bookable month
            var thisMonth = toDate(today);
            thisMonth.setDate(1);
            $("#calPrev").prop("disabled", view <= thisMonth);
            $("#calNext").prop("disabled", toText(second) >= last.substring(0, 8) + "01");

            // bar under the calendar
            $("#checkIn").val(checkIn);
            $("#checkOut").val(checkOut);
            $("#showIn").text(checkIn ? nice(checkIn) : "—");
            $("#showOut").text(checkOut ? nice(checkOut) : "—");
            $("#showNights").text(checkIn && checkOut ? nightsBetween(checkIn, checkOut) : "—");
            $("#findRooms").prop("disabled", !(checkIn && checkOut));

            var hint = $("#calHint");
            hint.toggleClass("ready", !!(checkIn && checkOut));
            if (checkIn && !checkOut) {
                hint.text(hint.data("out"));
            } else {
                hint.text(hint.data("in"));
            }
        }

        // first click = arrival, second click = departure, a click after that starts again
        $(document).on("click", ".bk-day", function () {
            var day = $(this).data("day");

            if (checkIn && !checkOut && canLeave(day)) {
                checkOut = day;
            } else if (canArrive(day)) {
                checkIn = day;
                checkOut = "";
            }
            draw();
        });

        $("#calPrev").on("click", function () {
            view.setMonth(view.getMonth() - 1);
            loadSoldOut();
        });

        $("#calNext").on("click", function () {
            view.setMonth(view.getMonth() + 1);
            loadSoldOut();
        });

        loadSoldOut();
    }

    // ===================== step 2: room cards =====================

    // the "Room 2" adults / children boxes save as soon as they change
    $(".no-js").hide();
    $(document).on("change", ".auto-submit", function () {
        $(this).closest("form").trigger("submit");
    });

    // "View room details" opens the 3 feature blocks under the card
    $(document).on("click", ".bk-details-btn", function () {
        var btn = $(this);
        var card = btn.closest(".bk-card");
        card.toggleClass("show-details");

        var open = card.hasClass("show-details");
        btn.html((open ? btn.data("hide") : btn.data("show")) +
            ' <i class="bx ' + (open ? "bx-up-arrow-alt" : "bx-down-arrow-alt") + '"></i>');
    });

    // ===================== step 3: extras =====================

    // "Add to stay" opens that service's form (only one open at a time)
    $(document).on("click", ".bk-extra-toggle", function () {
        var card = $(this).closest(".bk-extra");
        var wasOpen = card.hasClass("open");

        $(".bk-extra").removeClass("open");
        if (!wasOpen) {
            card.addClass("open");
        }
    });

    // after an error the open form is scrolled into view
    var openExtra = $(".bk-extra.open");
    if (openExtra.length) {
        openExtra[0].scrollIntoView({ block: "center" });
    }

    // ===================== booking page: pop-ups (cancel, check out) =====================

    // a button with data-open="#id" opens that pop-up
    $(document).on("click", "[data-open]", function () {
        $($(this).data("open")).addClass("show");
    });

    // X button, the dark area around the box, or Esc closes it
    $(document).on("click", ".guest-modal-close", function () {
        $(this).closest(".guest-modal").removeClass("show");
    });

    $(document).on("click", ".guest-modal", function (e) {
        if (e.target === this) {
            $(this).removeClass("show");
        }
    });

    $(document).on("keydown", function (e) {
        if (e.key === "Escape") {
            $(".guest-modal.show").removeClass("show");
        }
    });
});
