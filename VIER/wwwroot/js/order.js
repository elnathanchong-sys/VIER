// guest: Services page tabs, order form (steps, live total, free times, card box) and the receipt print button
// the guest tabs (guesttabs.js) can open these pages without a reload, so the page part is set up in initOrder()
document.addEventListener("DOMContentLoaded", function () {

    // ---------- Services page: category tabs ----------

    // show only the cards of the chosen category (empty = all), no page reload
    $(document).on("click", ".cat-tab", function () {
        var cat = $(this).data("cat");

        $(".cat-tab").removeClass("active");
        $(this).addClass("active");

        $(".svc-card").each(function () {
            var show = !cat || $(this).data("cat") === cat;
            $(this).toggle(show);
        });
    });

    // ---------- live total ----------

    // money text like the server: "RM 1,234.50" or "USD 6.90"
    function money(code, amount) {
        var text = amount.toFixed(2).replace(/\B(?=(\d{3})+(?!\d))/g, ",");
        return (code === "MYR" ? "RM" : code) + " " + text;
    }

    // price comes from the summary box, quantity and days from the form
    function updateTotal() {
        var summary = $("#summary");
        if (!summary.length) {
            return;
        }

        var price = parseFloat(summary.data("price")) || 0;
        var rate = parseFloat(summary.data("rate")) || 1;
        var code = summary.data("currency");
        var qty = parseInt($("#quantity").val()) || 0;
        var days = parseInt($("#days").val()) || 1;

        // services that are not per night / per day always count 1 day
        if (summary.data("uses-days") !== "yes") {
            days = 1;
        }

        // the card is always charged in MYR, other currencies are an estimate
        var totalMyr = price * qty * days;
        var shown = money(code, totalMyr * rate);

        $("#sumQty").text(qty);
        $("#sumDays").text(days);
        $("#sumTotal").text(shown);
        $("#sumMyr").text(money("MYR", totalMyr));
        $("#payTotal").text(money("MYR", totalMyr));
    }

    $(document).on("input change", "#quantity, #days", updateTotal);

    // ---------- date limits from the chosen booking (room) ----------

    // the date box only allows days inside the stay (the server checks again)
    function updateDates() {
        var option = $("#stayId option:selected");
        if (!option.length) {
            return;
        }

        var checkIn = option.data("checkin");
        var checkOut = option.data("checkout");
        var box = $("#serviceDate");

        // a stay that already started can't have orders in the past
        var today = new Date();
        var todayText = today.getFullYear() + "-" +
            String(today.getMonth() + 1).padStart(2, "0") + "-" +
            String(today.getDate()).padStart(2, "0");

        var min = checkIn > todayText ? checkIn : todayText;

        box.attr("min", min);
        box.attr("max", checkOut);

        // move the date inside the stay if it is outside
        var value = box.val();
        if (!value || value < min || value > checkOut) {
            box.val(min);
        }
    }

    // ---------- free times (greyed out before paying) ----------

    // ask the server which half-hour slots are still free for this date,
    // then disable the full / too late ones and say why in the option text
    var slotTimer = null;

    function loadSlots() {
        var select = $("#serviceSlot");
        if (!select.length || !$("#serviceDate").val()) {
            return;
        }

        $.get(select.data("url"), {
            serviceId: select.data("service"),
            stayId: $("#stayId").val(),
            date: $("#serviceDate").val(),
            quantity: $("#quantity").val(),
            days: $("#days").val()
        }, function (slots) {
            markSlots(select, slots, $("#slotHint"));
        });
    }

    // quantity / days are typed, so wait a moment before asking again
    function loadSlotsSoon() {
        clearTimeout(slotTimer);
        slotTimer = setTimeout(loadSlots, 350);
    }

    // another booking chosen: jump to the first free time in that stay
    $(document).on("change", "#stayId", function () {
        updateDates();

        var select = $("#serviceSlot");
        $.get("/Order/FirstTime", {
            serviceId: select.data("service"),
            stayId: $("#stayId").val(),
            quantity: $("#quantity").val(),
            days: $("#days").val()
        }, function (first) {
            if (first && first.date) {
                $("#serviceDate").val(first.date);
                select.val(first.slot);
            }
            loadSlots();
        }).fail(loadSlots);
    });
    $(document).on("change", "#serviceDate", loadSlots);
    $(document).on("input", "#quantity, #days", loadSlotsSoon);


    // "Use this time" puts the next available time into the form
    $(document).on("click", "#useNextTime", function () {
        var slot = $(this).data("slot");
        $("#serviceDate").val($(this).data("date"));

        // reload the free times for the new date, then pick the slot
        $.get($("#serviceSlot").data("url"), {
            serviceId: $("#serviceSlot").data("service"),
            stayId: $("#stayId").val(),
            date: $("#serviceDate").val(),
            quantity: $("#quantity").val(),
            days: $("#days").val()
        }, function (slots) {
            markSlots($("#serviceSlot"), slots, $("#slotHint"));
            $("#serviceSlot").val(slot);
        });
    });

    // ---------- card box ----------

    // keep only digits and add a space every 4 digits, then show the card type
    $(document).on("input", "#cardNumber", function () {
        var digits = this.value.replace(/\D/g, "").substring(0, 16);
        var groups = digits.match(/.{1,4}/g);
        this.value = groups ? groups.join(" ") : "";

        $("#cardType").text(cardType(digits));
    });

    // Visa starts with 4, MasterCard with 51-55 or 2221-2720 (same rule as the server)
    function cardType(digits) {
        if (digits.length === 0) {
            return "";
        }

        if (digits[0] === "4") {
            return "VISA";
        }

        var first2 = parseInt(digits.substring(0, 2));
        var first4 = parseInt(digits.substring(0, 4));

        if (first2 >= 51 && first2 <= 55) {
            return "MASTERCARD";
        }

        if (digits.length >= 4 && first4 >= 2221 && first4 <= 2720) {
            return "MASTERCARD";
        }

        return "";
    }

    // expiry: type 1228 and it becomes 12/28
    $(document).on("input", "#cardExpiry", function () {
        var digits = this.value.replace(/\D/g, "").substring(0, 4);
        if (digits.length > 2) {
            this.value = digits.substring(0, 2) + "/" + digits.substring(2);
        }
        else {
            this.value = digits;
        }
    });

    // CVV: digits only
    $(document).on("input", "#CardCvv", function () {
        this.value = this.value.replace(/\D/g, "").substring(0, 3);
    });

    // stop double payments when the button is pressed twice
    $(document).on("submit", "#orderForm", function () {
        $(this).find("button[type=submit]").prop("disabled", true);
    });

    // ---------- order page: one step at a time ----------
    // 2 Booking & time · 3 How many · 4 Payment (1 is the Services page, 5 the receipt)
    // without script the whole form shows like before

    var step = 2;

    function goStep(n, scroll) {
        step = n;
        $(".ostep").removeClass("active").filter("[data-step='" + n + "']").addClass("active");

        // step bar: earlier steps get a tick and can be clicked to go back
        $("#orderSteps li[data-step]").each(function () {
            var s = parseInt($(this).data("step"));
            if (s < 2 || s > 4) {
                return;
            }
            $(this).toggleClass("done can-go", s < n).toggleClass("current", s === n);
            $(this).find(".bk-step-no").html(s < n ? '<i class="bx bx-check"></i>' : s);
        });

        if (scroll) {
            var top = $("#orderSteps").offset().top - 20;
            if ($(window).scrollTop() > top) {
                window.scrollTo(0, top);
            }
        }
    }

    // the browser's own checks (required, min, max) for the boxes of this step only
    function stepOk(n) {
        var ok = true;
        $(".ostep[data-step='" + n + "']").find("input, select, textarea").each(function () {
            if (this.willValidate && !this.checkValidity()) {
                this.reportValidity();
                ok = false;
                return false;
            }
        });
        return ok;
    }

    function next() {
        if (stepOk(step)) {
            goStep(step + 1, true);
        }
    }

    $(document).on("click", "#orderForm [data-next]", next);

    $(document).on("click", "#orderForm [data-back]", function () {
        goStep(step - 1, true);
    });

    $(document).on("click", "#orderSteps li.can-go", function () {
        goStep(parseInt($(this).data("step")), true);
    });

    // Enter in a box before the payment step means Next (not Pay)
    $(document).on("keydown", "#orderForm.js-steps input", function (e) {
        if (e.key === "Enter" && step < 4) {
            e.preventDefault();
            next();
        }
    });

    function initSteps() {
        var form = $("#orderForm");
        if (!form.length) {
            return;
        }

        form.addClass("js-steps");

        // the server sent the form back with a mistake: open the first step that has one
        var start = 2;
        form.find(".ostep").each(function () {
            var errors = $(this).find(".field-error").filter(function () {
                return $.trim($(this).text()) !== "";
            });
            if (errors.length) {
                start = parseInt($(this).data("step"));
                return false;
            }
        });

        goStep(start, false);
    }

    // ---------- receipt ----------

    $(document).on("click", "[data-print]", function () {
        window.print();
    });

    // ---------- set up the page (first load, or opened from the guest tabs) ----------

    function initOrder() {
        updateTotal();

        if ($("#stayId").length) {
            updateDates();
            loadSlots();
        }

        initSteps();
    }

    initOrder();
    $(document).on("guestpane:loaded", initOrder);

});

// disable the full slots of a time dropdown (also used by mystay.js)
// slots = [{ slot: "07:30", label: "7:30 AM", reason: null or "why it is full" }]
function markSlots(select, slots, hint) {
    // signed out: the server sent the sign-in page instead of the list, leave the times as they are
    if (!Array.isArray(slots)) {
        return;
    }

    var fullWord = select.data("full");
    var freeCount = 0;

    // times outside the service's opening hours are not in the list at all, so hide them
    var inList = slots.map(function (s) { return s.slot; });
    select.find("option").each(function () {
        if (this.value !== "" && inList.indexOf(this.value) === -1) {
            $(this).prop("disabled", true).prop("hidden", true);
        }
        else {
            $(this).prop("hidden", false);
        }
    });

    slots.forEach(function (s) {
        var option = select.find("option[value='" + s.slot + "']");

        if (s.reason) {
            option.prop("disabled", true);
            option.text(s.label + " · " + fullWord);
            option.attr("title", s.reason);
        }
        else {
            option.prop("disabled", false);
            option.text(s.label);
            option.removeAttr("title");
            freeCount++;
        }
    });

    // a time that just became full can't stay chosen
    if (select.find("option:selected").prop("disabled")) {
        select.val("");
    }

    // tell the guest when the whole day is full (a warning box, see .day-full in order.css)
    if (hint && hint.length) {
        var dayFull = slots.length > 0 && freeCount === 0;
        hint.find("span").text(dayFull ? select.data("none") : "");
        hint.toggleClass("show", dayFull);
    }
}
