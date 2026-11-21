// maintenance: My Jobs page
// (opening / closing pop-ups is done in housekeeping.js)
document.addEventListener("DOMContentLoaded", function () {

    // Done button: copy the job's details into the "What did you fix?" pop-up
    $(document).on("click", ".done-btn", function () {
        var btn = $(this);

        $("#doneId").val(btn.data("id"));
        $("#doneVersion").val(btn.data("version"));
        $("#doneTicket").text(btn.data("ticket"));
        $("#doneRoom").text(btn.data("room"));
        $("#fixNote").val("");

        $("#doneModal").addClass("show");
        $("#fixNote").focus();
    });

});
