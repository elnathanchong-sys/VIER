// housekeeping pages (pop-ups on the Cleaning Board)
document.addEventListener("DOMContentLoaded", function () {

    // open a pop-up: the button says which one with data-open="#createModal"
    $(document).on("click", "[data-open]", function () {
        var target = $(this).data("open");
        $(target).addClass("show");

        // put the cursor in the first box of the form
        $(target).find("input:visible, textarea:visible").first().focus();
    });

    // close a pop-up (X button or Back button)
    $(document).on("click", ".modal-close", function () {
        $(this).closest(".modal").removeClass("show");
    });

    // clicking the dark area outside the box also closes it
    $(document).on("click", ".modal", function (e) {
        // e.target is what was clicked, only close if it was the dark background itself
        if (e.target === this) {
            $(this).removeClass("show");
        }
    });

    // Esc key closes any open pop-up
    $(document).on("keydown", function (e) {
        if (e.key === "Escape") {
            $(".modal.show").removeClass("show");
        }
    });

    // cancel button in the table: copy the task's details into the cancel pop-up
    $(document).on("click", ".cancel-btn", function () {
        var btn = $(this);

        $("#cancelId").val(btn.data("id"));
        $("#cancelVersion").val(btn.data("version"));
        $("#cancelRoom").text(btn.data("room"));
        $("#cancelReason").val("");

        $("#cancelModal").addClass("show");
        $("#cancelReason").focus();
    });

    // My Tasks: "DND - skip today" closes the task for good, so ask first
    // (confirm() shows a yes/no box, preventDefault() stops the form if the housekeeper says no)
    $(document).on("submit", ".dnd-form", function (e) {
        var room = $(this).data("room");
        if (!confirm("Skip room " + room + " for today because of the Do Not Disturb sign?")) {
            e.preventDefault();
        }
    });

    // room number box: change letters to capitals while typing
    $(document).on("input", "input.upper", function () {
        this.value = this.value.toUpperCase();
    });

});
