// staff sidebar (open / close)

// this part runs straight away (before the page is drawn)
// so a closed sidebar does not flash open first
var SIDEBAR_KEY = "vier-sidebar";

try {
    if (localStorage.getItem(SIDEBAR_KEY) == "closed") {
        // the class is put on <html> because <body> does not exist yet
        document.documentElement.classList.add("sidebar-closed");
    }
} catch (e) {
    // localStorage blocked, just keep the sidebar open
}

document.addEventListener("DOMContentLoaded", function () {

    // allow the open/close animation only after the page has loaded
    setTimeout(function () {
        document.documentElement.classList.add("sidebar-ready");
    }, 50);

    // correct tooltip if the sidebar was already closed from last time
    if ($("html").hasClass("sidebar-closed")) {
        $(".sidebar-toggle").attr("title", "Expand sidebar");
    }

    // keep the sidebar scrolled where it was when you open another page
    var nav = $(".sidebar-nav");
    try {
        nav.scrollTop(parseInt(sessionStorage.getItem("vier-sidebar-scroll")) || 0);
    } catch (e) {
        // sessionStorage blocked
    }
    $(window).on("pagehide", function () {
        try {
            sessionStorage.setItem("vier-sidebar-scroll", nav.scrollTop());
        } catch (e) {
            // sessionStorage blocked
        }
    });

    // collapse button
    $(document).on("click", ".sidebar-toggle", function () {
        // toggleClass adds the class if it is missing, removes it if it is there
        $("html").toggleClass("sidebar-closed");

        // remember the choice for the next page
        var closed = $("html").hasClass("sidebar-closed");
        try {
            localStorage.setItem(SIDEBAR_KEY, closed ? "closed" : "open");
        } catch (e) {
            // localStorage blocked
        }

        // change the button tooltip
        $(this).attr("title", closed ? "Expand sidebar" : "Collapse sidebar");
    });

});
