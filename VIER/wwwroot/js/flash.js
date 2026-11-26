// flash messages hide after 5 seconds (paused on hover) or when X is clicked
document.addEventListener("DOMContentLoaded", function () {

    // slide the toast out, then remove it from the page
    function hideToast(toast) {
        toast.classList.add("hide");

        // wait for the slide-out animation (0.3s) before removing it
        setTimeout(function () {
            toast.remove();
        }, 300);
    }

    // every toast hides itself when its 5 second timer line runs out
    // (the line stops while the mouse is on the toast, so there is time to read it)
    document.querySelectorAll(".toast").forEach(function (toast) {
        const timer = toast.querySelector(".toast-timer");
        timer.addEventListener("animationend", function () {
            hideToast(toast);
        });

        // computers set to "reduce motion" have no animation, so use a normal 5 second timer
        if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
            setTimeout(function () {
                hideToast(toast);
            }, 5000);
        }
    });

    // Close button
    $(document).on("click", ".toast-close", function () {
        hideToast($(this).closest(".toast")[0]);
    });

});
