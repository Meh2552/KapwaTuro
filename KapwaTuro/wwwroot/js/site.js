// Runs on every page.

// Ignore the second click when someone double clicks a button that sends a form.
document.addEventListener('submit', function (e) {
    var form = e.target;
    if (e.defaultPrevented || form.method !== 'post') return; // not sent (ex. they clicked No), or just a search
    if (form.dataset.sent) {
        e.preventDefault();
        return;
    }
    form.dataset.sent = 'yes';
});

// when they press the Back button the browser can show the old page, so let the forms work again
window.addEventListener('pageshow', function () {
    document.querySelectorAll('form[data-sent]').forEach(function (form) {
        delete form.dataset.sent;
    });
});
