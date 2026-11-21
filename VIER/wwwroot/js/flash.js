// flash messages hide after 5 seconds or when Close is clicked
document.addEventListener("DOMContentLoaded", function () {

    // slide the toast out, then remove it from the page
    function hideToast(toast) {
        toast.classList.add("hide");

        // wait for the slide-out animation (0.3s) before removing it
        setTimeout(function () {
            toast.remove();
        }, 300);
    }

    // every toast on the page hides itself after 5 seconds
    document.querySelectorAll(".toast").forEach(function (toast) {
        setTimeout(function () {
            hideToast(toast);
        }, 5000);
    });

    // Close button
    $(document).on("click", ".toast-close", function () {
        hideToast($(this).closest(".toast")[0]);
    });

});
