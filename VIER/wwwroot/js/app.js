// Close button
$(document).on('click', '.alert-close', e => {
    $(e.currentTarget).closest('.alert').fadeOut(150);
});
