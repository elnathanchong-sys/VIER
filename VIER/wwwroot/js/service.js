// service list form + service board (staff side)
document.addEventListener("DOMContentLoaded", function () {

    // ---------- service form ----------

    // the limit number is only needed when a limit is chosen
    function updateLimit() {
        var type = $("#limitType").val();
        var box = $("#limitValue");

        if (type === "None") {
            box.val("");
            box.prop("disabled", true);
        }
        else {
            box.prop("disabled", false);
        }
    }

    // housekeeper services always have live stages (they follow the delivery task)
    function updateTracked() {
        var handler = $("#handledBy").val();
        var box = $("#isTracked");

        if (handler === "Housekeeper") {
            box.prop("checked", true);
            box.prop("disabled", true);
        }
        else {
            box.prop("disabled", false);
        }
    }

    // example under "Charged" so the admin picks the right one
    function updateChargeHint() {
        var hint = $("#chargeUnit option:selected").data("hint");
        $("#chargeHint").text(hint || "");
    }

    // only run on the form page
    if ($("#limitType").length) {
        updateLimit();
        updateTracked();
        updateChargeHint();
    }

    $(document).on("change", "#limitType", updateLimit);
    $(document).on("change", "#handledBy", updateTracked);
    $(document).on("change", "#chargeUnit", updateChargeHint);

    // show the chosen photo before saving
    $(document).on("change", "#photoInput", function () {
        var file = this.files[0];
        if (!file) {
            return;
        }

        var reader = new FileReader();
        reader.onload = function (e) {
            $("#photoPreview").html("<img src='" + e.target.result + "' alt='New photo' />");
        };
        reader.readAsDataURL(file);
    });

    // a disabled checkbox is not sent, so turn it back on just before saving
    // (the server also forces it for housekeeper services)
    $(document).on("submit", "form", function () {
        $(this).find("#isTracked").prop("disabled", false);
    });

    // ---------- service board ----------

    // housekeeping.js fills the id, version and order number of the cancel pop-up,
    // this only adds the refund amount
    $(document).on("click", ".cancel-btn", function () {
        $("#cancelAmount").text($(this).data("amount"));
    });

});
