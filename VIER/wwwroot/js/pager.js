// staff lists: 10 rows per page ("Showing 1–10 of 54 · Previous 1 2 3 Next")
// any <tbody data-pager="10"> gets pages; the filters and search stay on the server,
// this only splits the rows that are already on the page
document.addEventListener("DOMContentLoaded", function () {

    $("tbody[data-pager]").each(function (index) {
        var body = $(this);
        var perPage = parseInt(body.data("pager")) || 10;
        var rows = body.children("tr");
        var total = rows.length;
        var pages = Math.ceil(total / perPage);

        if (pages <= 1) {
            return;
        }

        // remember the page for this list, so it stays after an action (e.g. Cancel) reloads the page
        var key = "page:" + location.pathname + location.search + ":" + index;
        var page = Math.min(parseInt(sessionStorage.getItem(key)) || 1, pages);

        var pager = $('<nav class="list-pager"></nav>');
        body.closest("table").after(pager);

        function show() {
            rows.each(function (i) {
                $(this).toggle(i >= (page - 1) * perPage && i < page * perPage);
            });

            var from = (page - 1) * perPage + 1;
            var to = Math.min(page * perPage, total);
            var html = '<span class="list-pager-info">Showing ' + from + "–" + to + " of " + total + "</span>";

            html += page > 1 ? '<a href="#" data-go="' + (page - 1) + '">Previous</a>' : '<span class="off">Previous</span>';
            for (var p = 1; p <= pages; p++) {
                html += p === page ? '<span class="now">' + p + "</span>" : '<a href="#" data-go="' + p + '">' + p + "</a>";
            }
            html += page < pages ? '<a href="#" data-go="' + (page + 1) + '">Next</a>' : '<span class="off">Next</span>';

            pager.html(html);
            sessionStorage.setItem(key, page);
        }

        pager.on("click", "a[data-go]", function (e) {
            e.preventDefault();
            page = parseInt($(this).data("go"));
            show();

            // back to the top of the list
            body.closest("table")[0].scrollIntoView({ block: "start", behavior: "smooth" });
        });

        show();
    });
});
