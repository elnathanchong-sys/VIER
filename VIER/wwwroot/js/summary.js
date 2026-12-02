// operation summary pages: grow the bars after the page loads
document.addEventListener("DOMContentLoaded", function () {

    // each bar keeps its size (0 to 100) in a data attribute,
    // setting it after load makes the bar slide out (see the transition in summary.css)
    $(".bar-fill").each(function () {
        $(this).css("width", $(this).data("width") + "%");
    });

    // the 7-day chart grows upwards
    $(".week-bar").each(function () {
        $(this).css("height", $(this).data("height") + "%");
    });


    // Sales Report: Print button (the page has its own print layout in summary.css)
    $(document).on("click", "[data-print]", function () {
        window.print();
    });
});
