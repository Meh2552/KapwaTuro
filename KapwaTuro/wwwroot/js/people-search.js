// Live search on the Messages page.
// While you type a name, it asks the server for matching people (/Messages?handler=Search&q=...)
// and shows them under the box. Clicking one opens the chat with that person.
// If you press Enter without picking anyone, the form shows the full results list instead.
(function () {
    var box = document.getElementById('people-search');
    var list = document.getElementById('people-suggestions');
    if (!box || !list) return;

    var timer = null;       // so we don't ask the server on every single key press
    var results = [];       // the people we are showing
    var highlighted = -1;   // which one is selected with the arrow keys

    box.addEventListener('input', function () {
        clearTimeout(timer);
        var text = box.value.trim();
        if (text.length < 2) {
            hide();
            return;
        }
        // wait a bit after the last key press before searching
        timer = setTimeout(function () {
            search(text);
        }, 250);
    });

    function search(text) {
        fetch('/Messages?handler=Search&q=' + encodeURIComponent(text))
            .then(function (response) { return response.json(); })
            .then(function (people) {
                // ignore old answers if the user kept typing
                if (box.value.trim() !== text) return;
                results = people;
                highlighted = -1;
                draw(text);
            }, function () {
                hide(); // something went wrong, just close the list
            });
    }

    function draw(text) {
        list.innerHTML = '';

        if (results.length === 0) {
            var empty = document.createElement('div');
            empty.className = 'kt-people-empty';
            empty.textContent = text.charAt(0) === '@'
                ? 'Nobody with the username "' + text + '" was found.'
                : 'Nobody named "' + text + '" was found.';
            list.appendChild(empty);
            show();
            return;
        }

        for (var i = 0; i < results.length; i++) {
            var person = results[i];

            var item = document.createElement('a');
            item.className = 'kt-people-item';
            item.href = '/Messages/Thread/' + encodeURIComponent(person.username);
            item.setAttribute('role', 'option');
            item.id = 'person-' + i;

            // round circle with the first letter of their name
            var avatar = document.createElement('span');
            avatar.className = 'kt-people-avatar';
            avatar.textContent = person.name.charAt(0).toUpperCase();
            item.appendChild(avatar);

            var info = document.createElement('span');
            info.className = 'kt-people-info';
            var name = document.createElement('b');
            name.textContent = person.name;
            var extra = document.createElement('small');
            extra.textContent = '@' + person.username + (person.school ? ' · ' + person.school : '');
            info.appendChild(name);
            info.appendChild(extra);
            item.appendChild(info);

            list.appendChild(item);
        }
        show();
    }

    function show() {
        list.hidden = false;
        box.setAttribute('aria-expanded', 'true');
    }

    function hide() {
        list.hidden = true;
        list.innerHTML = '';
        results = [];
        highlighted = -1;
        box.setAttribute('aria-expanded', 'false');
        box.removeAttribute('aria-activedescendant');
    }

    function moveHighlight(change) {
        if (results.length === 0) return;
        highlighted += change;
        if (highlighted < 0) highlighted = results.length - 1;
        if (highlighted >= results.length) highlighted = 0;

        var items = list.querySelectorAll('.kt-people-item');
        for (var i = 0; i < items.length; i++) {
            items[i].classList.toggle('active', i === highlighted);
        }
        box.setAttribute('aria-activedescendant', 'person-' + highlighted);
    }

    // arrow keys move through the list, Enter opens the chat, Esc closes the list
    box.addEventListener('keydown', function (e) {
        if (list.hidden) return;
        if (e.key === 'ArrowDown') {
            e.preventDefault();
            moveHighlight(1);
        } else if (e.key === 'ArrowUp') {
            e.preventDefault();
            moveHighlight(-1);
        } else if (e.key === 'Enter' && highlighted >= 0) {
            e.preventDefault();
            window.location.href = '/Messages/Thread/' + encodeURIComponent(results[highlighted].username);
        } else if (e.key === 'Escape') {
            hide();
        }
    });

    // close the list when clicking somewhere else
    document.addEventListener('click', function (e) {
        if (!box.parentNode.contains(e.target)) hide();
    });
})();
