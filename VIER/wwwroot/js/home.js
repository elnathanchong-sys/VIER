// homepage: carousel, see-through header, photos, Details pop-up
document.addEventListener("DOMContentLoaded", function () {

    // ---------- carousel ----------
    var slides = $(".hero .slide");
    var current = 0;
    var timer = null;

    // show slide number "index" and hide the others
    function showSlide(index) {
        // wrap around: after the last slide go back to the first, and the other way
        if (index >= slides.length) index = 0;
        if (index < 0) index = slides.length - 1;

        slides.removeClass("active");
        slides.eq(index).addClass("active");
        current = index;

        $("#heroNow").text(current + 1);
    }

    // move to the next slide every 5 seconds
    function startTimer() {
        if (slides.length > 1) {
            timer = setInterval(function () {
                showSlide(current + 1);
            }, 5000);
        }
    }

    // restart the 5 seconds after someone clicks an arrow
    function restartTimer() {
        clearInterval(timer);
        startTimer();
    }

    $("#heroNext").on("click", function () {
        showSlide(current + 1);
        restartTimer();
    });

    $("#heroPrev").on("click", function () {
        showSlide(current - 1);
        restartTimer();
    });

    startTimer();

    // ---------- header ----------
    // the header is see-through on top of the carousel,
    // after scrolling down it gets a normal background ("solid")
    function updateHeader() {
        if (window.scrollY > 80) {
            $(".site-header.overlay").addClass("solid");
        } else {
            $(".site-header.overlay").removeClass("solid");
        }
    }

    $(window).on("scroll", updateHeader);
    updateHeader();

    // ---------- photos that are not there yet ----------
    // a missing photo would show a broken icon, so hide it and keep the grey box
    function hideIfMissing(img) {
        img.classList.add("missing");
    }

    document.querySelectorAll(".photo img, .slide img").forEach(function (img) {
        // already failed before this code ran
        if (img.complete && img.naturalWidth === 0 && img.getAttribute("src") != "") {
            hideIfMissing(img);
        }
        // fails later
        img.addEventListener("error", function () {
            hideIfMissing(img);
        });
    });

    // ---------- Details / Reserve pop-up ----------
    // each button carries its own text in data-title, data-hours, data-text, data-img
    $(document).on("click", ".info-btn", function () {
        var btn = $(this);

        $("#infoTitle").text(btn.data("title"));
        $("#infoHours").text(btn.data("hours"));
        $("#infoDesc").text(btn.data("text"));
        $("#infoImg").removeClass("missing").attr("src", btn.data("img"));

        $("#infoModal").addClass("show");
    });

    // close: X button, click outside the box, or Esc
    $(document).on("click", ".info-close", function () {
        $("#infoModal").removeClass("show");
    });

    $(document).on("click", "#infoModal", function (e) {
        if (e.target === this) {
            $(this).removeClass("show");
        }
    });

    $(document).on("keydown", function (e) {
        if (e.key === "Escape") {
            $("#infoModal").removeClass("show");
        }
    });


    // ---------- gallery strip: never-ending loop ----------

    // copy the photos once (hidden from screen readers), then the CSS animation slides the track
    var track = $(".gallery-track");
    if (track.length) {
        track.children().clone().attr("aria-hidden", "true").appendTo(track);
        track.addClass("moving");
    }

});
