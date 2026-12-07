// TEMPORARY: Demo clock (presentation only) - the "skip time" panel
// the ring, the calendar and the typed date/time all change one "target" time and stay in step
document.addEventListener("DOMContentLoaded", function () {

    var modal = $("#dcModal");
    if (!modal.length) {
        return;
    }

    var HOUR = 3600000;
    var DAY = 24 * HOUR;
    var R = 100;                          // ring radius in the SVG
    var CIRCLE = 2 * Math.PI * R;
    var months = ["January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December"];
    var days = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];

    // hotel time when the page was made, moved on by the time the page has been open
    var loadedAt = Date.now();
    var hotelAtLoad = parse(modal.data("now"));
    var realAtLoad = parse(modal.data("real"));

    var now, real, target, view;
    var monthCache = {};                  // "2026-11": {"2026-12-03": {arrive, leave}}

    // "2026-12-03T15:05:00" -> Date (local time, no time-zone shift)
    function parse(text) {
        var p = text.split(/[-T:]/);
        return new Date(+p[0], +p[1] - 1, +p[2], +p[3] || 0, +p[4] || 0, +p[5] || 0);
    }

    function pad(n) {
        return String(n).padStart(2, "0");
    }

    function dateText(d) {
        return d.getFullYear() + "-" + pad(d.getMonth() + 1) + "-" + pad(d.getDate());
    }

    function timeText(d) {
        return pad(d.getHours()) + ":" + pad(d.getMinutes());
    }

    // "3:05 PM"
    function clockText(d) {
        var h = d.getHours() % 12 || 12;
        return h + ":" + pad(d.getMinutes()) + " " + (d.getHours() < 12 ? "AM" : "PM");
    }

    function sameDay(a, b) {
        return dateText(a) === dateText(b);
    }

    function hotelNow() {
        return new Date(hotelAtLoad.getTime() + (Date.now() - loadedAt));
    }

    function realNow() {
        return new Date(realAtLoad.getTime() + (Date.now() - loadedAt));
    }

    // keep the target between the real time (going back is allowed down to there) and 60 days ahead
    function setTarget(d) {
        var min = real.getTime();
        var max = real.getTime() + 60 * DAY;
        target = new Date(Math.min(Math.max(d.getTime(), min), max));
        draw();
    }

    // ---------- drawing ----------

    function draw() {
        var wait = target - now;
        var dayPart = Math.floor(wait / DAY);
        var hourPart = (wait - dayPart * DAY) / HOUR;     // 0 to 24, shown on the ring
        var angle = hourPart / 24 * 2 * Math.PI;

        // the bright arc from "now" to the handle
        $("#dcArc").attr("stroke-dasharray", (hourPart / 24 * CIRCLE) + " " + CIRCLE);
        $("#dcHandle").attr("cx", 130 + R * Math.sin(angle)).attr("cy", 130 - R * Math.cos(angle));

        // "Wait 1 d 6 h 15 min" (or "Go back 3 h" when the target is earlier)
        var total = Math.round(Math.abs(wait) / 60000);
        var dd = Math.floor(total / 1440), h = Math.floor(total % 1440 / 60), m = total % 60;
        var parts = [];
        if (dd > 0) parts.push(dd + " d");
        if (h > 0) parts.push(h + " h");
        if (m > 0) parts.push(m + " min");
        $("#dcWait").text((wait < 0 ? "Go back " : "Wait ") + (parts.length ? parts.join(" ") : "0 h"));

        $("#dcFrom").text(clockText(now));
        $("#dcTo").text((sameDay(now, target) ? "" : days[target.getDay()] + " " + target.getDate() + " " + months[target.getMonth()].substring(0, 3) + ", ") + clockText(target));

        // sun in the day, moon at night
        var day = target.getHours() >= 6 && target.getHours() < 18;
        $("#dcIcon").attr("class", "bx " + (day ? "bx-sun" : "bx-moon"));

        $("#dcDate").val(dateText(target));
        $("#dcTime").val(timeText(target));
        $("#dcTarget").val(dateText(target) + "T" + timeText(target) + ":00");

        drawCalendar();
    }

    function drawCalendar() {
        var first = new Date(view.getFullYear(), view.getMonth(), 1);
        var key = first.getFullYear() + "-" + pad(first.getMonth() + 1);
        var marks = monthCache[key];

        if (marks === undefined) {
            monthCache[key] = {};
            $.getJSON("/DemoClock/Month", { year: first.getFullYear(), month: first.getMonth() + 1 }, function (data) {
                monthCache[key] = data;
                drawCalendar();
            });
            marks = {};
        }

        $("#dcMonth").text(months[first.getMonth()] + " " + first.getFullYear());

        var html = "";
        ["Mo", "Tu", "We", "Th", "Fr", "Sa", "Su"].forEach(function (w) {
            html += '<span class="dc-week">' + w + "</span>";
        });

        for (var i = 0; i < (first.getDay() + 6) % 7; i++) {
            html += "<span></span>";
        }

        var last = new Date(real.getTime() + 60 * DAY);
        for (var d = new Date(first); d.getMonth() === first.getMonth(); d.setDate(d.getDate() + 1)) {
            var text = dateText(d);
            var off = text < dateText(real) || text > dateText(last);
            var css = "dc-d" + (sameDay(d, now) ? " today" : "") + (sameDay(d, target) ? " picked" : "");
            var m = marks[text];

            html += '<button type="button" class="' + css + '" data-day="' + text + '"' + (off ? " disabled" : "") + ">" + d.getDate();
            if (m) {
                html += '<span class="dc-dots">' + (m.arrive ? '<i class="in"></i>' : "") + (m.leave ? '<i class="out"></i>' : "") + "</span>";
            }
            html += "</button>";
        }

        $("#dcCal").html(html);
        loadDay();
    }

    // what happens on the picked day (counts only)
    var shownDay = "";
    function loadDay() {
        var text = dateText(target);
        if (text === shownDay) {
            return;
        }
        shownDay = text;

        $("#dcDayTitle").text(days[target.getDay()] + ", " + target.getDate() + " " + months[target.getMonth()] + " " + target.getFullYear());
        $.getJSON("/DemoClock/Day", { date: text }, function (lines) {
            var html = lines.length ? "" : '<li class="dc-none">Nothing booked this day.</li>';
            lines.forEach(function (l) {
                html += "<li>" + $("<span>").text(l).html() + "</li>";
            });
            $("#dcDay").html(html);
        });
    }

    // ---------- ring: drag the handle ----------

    var dragging = false;

    function fromPointer(e) {
        var box = document.getElementById("dcSvg").getBoundingClientRect();
        var x = (e.clientX - box.left) / box.width * 260 - 130;
        var y = (e.clientY - box.top) / box.height * 260 - 130;

        // 0 at the top, going clockwise; snapped to 15 minutes
        var angle = Math.atan2(x, -y);
        if (angle < 0) angle += 2 * Math.PI;
        var hours = Math.round(angle / (2 * Math.PI) * 24 * 4) / 4;

        var dayPart = Math.floor((target - now) / DAY);
        setTarget(new Date(now.getTime() + dayPart * DAY + hours * HOUR));
    }

    $("#dcSvg").on("pointerdown", function (e) {
        dragging = true;
        this.setPointerCapture(e.pointerId);
        fromPointer(e);
    }).on("pointermove", function (e) {
        if (dragging) fromPointer(e);
    }).on("pointerup pointercancel", function () {
        dragging = false;
    });

    // ---------- calendar ----------

    $(document).on("click", "#dcCal .dc-d", function () {
        var d = parse($(this).data("day") + "T" + timeText(target) + ":00");
        view = new Date(d.getFullYear(), d.getMonth(), 1);
        setTarget(d);
    });

    $("#dcPrev").on("click", function () {
        view.setMonth(view.getMonth() - 1);
        drawCalendar();
    });

    $("#dcNext").on("click", function () {
        view.setMonth(view.getMonth() + 1);
        drawCalendar();
    });

    // ---------- typed date / time ----------

    $("#dcDate, #dcTime").on("change", function () {
        if ($("#dcDate").val() && $("#dcTime").val()) {
            var d = parse($("#dcDate").val() + "T" + $("#dcTime").val() + ":00");
            view = new Date(d.getFullYear(), d.getMonth(), 1);
            setTarget(d);
        }
    });

    // ---------- quick buttons ----------

    // "Today 3:05 PM" = 3:05 pm on the real today, even if the clock was moved to another day
    // the next time the clock shows hh:mm (today if still ahead, else tomorrow)
    function next(hh, mm) {
        var d = new Date(now.getFullYear(), now.getMonth(), now.getDate(), hh, mm);
        if (d <= now) d.setDate(d.getDate() + 1);
        return d;
    }

    $(document).on("click", ".dc-quick button", function () {
        var q = $(this).data("quick");
        var d = q === "hour" ? new Date(target.getTime() + HOUR)
              : q === "minushour" ? new Date(target.getTime() - HOUR)
              : q === "day" ? new Date(target.getTime() + DAY)
              : q === "minusday" ? new Date(target.getTime() - DAY)
              : q === "today" ? new Date(real.getFullYear(), real.getMonth(), real.getDate(), 15, 5)
              : q === "checkin" ? next(15, 5)
              : next(11, 5);
        view = new Date(d.getFullYear(), d.getMonth(), 1);
        setTarget(d);
    });

    // ---------- open / close ----------

    function open() {
        now = hotelNow();
        now.setSeconds(0, 0);
        real = realNow();
        real.setSeconds(0, 0);
        view = new Date(now.getFullYear(), now.getMonth(), 1);
        shownDay = "";
        setTarget(new Date(now.getTime()));
        modal.addClass("show");
    }

    function close() {
        modal.removeClass("show");
    }

    $("#dcOpen").on("click", open);
    modal.on("click", ".dc-close, .dc-cancel", close);
    modal.on("click", function (e) {
        if (e.target === this) close();
    });
    $(document).on("keydown", function (e) {
        if (e.key === "Escape") close();
    });
});
