// Homepage Banners page (manager)
document.addEventListener("DOMContentLoaded", function () {

    // show the chosen photo before uploading
    $(document).on("change", "#photo", function () {
        var file = this.files[0];
        if (!file) {
            return;
        }

        // FileReader reads the photo from the computer so we can show it without uploading
        var reader = new FileReader();
        reader.onload = function (e) {
            $("#photoPreview").attr("src", e.target.result).removeClass("hidden");
            $("#photoHint").addClass("hidden");
        };
        reader.readAsDataURL(file);
    });

    // Edit button: copy the banner's text into the edit pop-up
    $(document).on("click", ".edit-btn", function () {
        var btn = $(this);

        $("#editId").val(btn.data("id"));
        $("#editTitle").val(btn.data("title"));
        $("#editSubtitle").val(btn.data("subtitle"));

        $("#editModal").addClass("show");
        $("#editTitle").focus();
    });

    // ask before deleting (the photo file is deleted too)
    $(document).on("submit", ".delete-form", function (e) {
        if (!confirm("Delete this banner? The photo will be removed for good.")) {
            e.preventDefault(); // stop the form from sending
        }
    });

});
