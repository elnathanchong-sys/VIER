// admin: room type + room forms
document.addEventListener("DOMContentLoaded", function () {

    // show the chosen photo straight away
    // (each file box has an id, and its preview box has data-preview-for="that id")
    $(document).on("change", ".photo-input", function () {
        var file = this.files[0];
        if (!file) {
            return;
        }

        var preview = $("[data-preview-for='" + this.id + "']");
        var reader = new FileReader();
        reader.onload = function (e) {
            preview.html("<img src='" + e.target.result + "' alt='New photo' />");
        };
        reader.readAsDataURL(file);
    });

    // room number: change letters to capitals while typing
    $(document).on("input", "input.upper", function () {
        this.value = this.value.toUpperCase();
    });
});
