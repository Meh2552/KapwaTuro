// Calendar date + time picker for booking a tutoring session (Tutoring/Details page).
//
// 1. The student picks how long (30 min - 6 hours) with the duration slider or the quick pick buttons.
// 2. They click a day on the calendar.
// 3. They set the start time by typing it in the time box OR dragging the slider (they stay in sync).
//    The timeline under the slider shows the tutor's booked times in grey and the chosen time in green.
//
// The chosen start goes into the hidden input "booking-date" as "yyyy-MM-ddTHH:mm" so the server can read it.
// Times are worked out in "minutes since midnight" (ex. 10:30 AM = 630) because that makes the math easy.
(function () {
    var picker = document.getElementById('booking-picker');
    if (!picker) return;

    // ---- elements ----
    var input = document.getElementById('booking-date');
    var errorText = document.getElementById('booking-date-error');
    var grid = picker.querySelector('[data-grid]');
    var title = picker.querySelector('[data-title]');
    var prevBtn = picker.querySelector('[data-prev]');
    var nextBtn = picker.querySelector('[data-next]');
    var timeArea = picker.querySelector('[data-time-area]');
    var dayHint = picker.querySelector('[data-day-hint]');
    var timeBox = document.getElementById('start-time');
    var slider = document.getElementById('start-slider');
    var endText = picker.querySelector('[data-end-text]');
    var timeline = picker.querySelector('[data-timeline]');
    var timelineLabels = picker.querySelector('[data-timeline-labels]');
    var statusText = picker.querySelector('[data-status]');
    var chosen = picker.querySelector('[data-chosen]');
    var durationSlider = document.getElementById('duration-slider');
    var durationText = document.getElementById('duration-text');
    var durationChips = document.querySelectorAll('.kt-duration-chip');

    // ---- settings from the server ----
    var dayStart = parseInt(picker.dataset.startHour) * 60;  // 8 AM = 480
    var dayEnd = parseInt(picker.dataset.endHour) * 60;      // 8 PM = 1200
    var step = parseInt(picker.dataset.step);                // 5 minutes
    var daysAhead = parseInt(picker.dataset.days);
    var rate = parseFloat(picker.dataset.rate || '0');       // price per hour (0 = free)

    // the tutor's booked sessions, grouped by day: { "2026-11-22": [[600, 720], ...] }
    var busyByDay = {};
    var busyList = JSON.parse(picker.dataset.busy || '[]');
    for (var b = 0; b < busyList.length; b++) {
        var startParts = busyList[b][0].split('T');
        var endParts = busyList[b][1].split('T');
        var key = startParts[0];
        if (!busyByDay[key]) busyByDay[key] = [];
        busyByDay[key].push([toMinutes(startParts[1]), toMinutes(endParts[1])]);
    }

    var monthNames = ['January', 'February', 'March', 'April', 'May', 'June', 'July',
        'August', 'September', 'October', 'November', 'December'];
    var dayNames = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];

    var today = new Date();
    today.setHours(0, 0, 0, 0);
    var lastDay = new Date(today);
    lastDay.setDate(lastDay.getDate() + daysAhead);

    var selectedDay = null;  // the day the user clicked
    var startMin = null;     // the start time in minutes since midnight

    // if the form came back with an error, show what they picked before
    if (input.value) {
        var p = input.value.split('T');
        var d = p[0].split('-');
        selectedDay = new Date(parseInt(d[0]), parseInt(d[1]) - 1, parseInt(d[2]));
        startMin = toMinutes(p[1]);
    }
    var shownMonth = selectedDay ? new Date(selectedDay) : new Date(today);
    shownMonth.setDate(1);

    // ---- helpers ----
    function pad(n) {
        return n < 10 ? '0' + n : '' + n;
    }

    // "10:30" -> 630
    function toMinutes(hhmm) {
        var parts = hhmm.split(':');
        return parseInt(parts[0]) * 60 + parseInt(parts[1]);
    }

    // 630 -> "10:30" (for the time box and the hidden input)
    function toHHMM(minutes) {
        return pad(Math.floor(minutes / 60)) + ':' + pad(minutes % 60);
    }

    // 630 -> "10:30 AM" (for showing to people)
    function niceTime(minutes) {
        var h = Math.floor(minutes / 60);
        var m = minutes % 60;
        var h12 = h % 12 === 0 ? 12 : h % 12;
        return h12 + ':' + pad(m) + ' ' + (h < 12 ? 'AM' : 'PM');
    }

    function dayKey(day) {
        return day.getFullYear() + '-' + pad(day.getMonth() + 1) + '-' + pad(day.getDate());
    }

    function sameDay(a, b) {
        return a && b && a.getFullYear() === b.getFullYear() && a.getMonth() === b.getMonth() && a.getDate() === b.getDate();
    }

    function lengthMinutes() {
        return parseInt(durationSlider.value);
    }

    // 90 -> "1 hr 30 min" (same as Ui.Duration on the server)
    function durationLabel(minutes) {
        var h = Math.floor(minutes / 60);
        var m = minutes % 60;
        var text = '';
        if (h > 0) text = h === 1 ? '1 hr' : h + ' hrs';
        if (m > 0) text = (text + ' ' + m + ' min').trim();
        return text;
    }

    // latest start so the session still ends by 8 PM
    function latestStart() {
        return dayEnd - lengthMinutes();
    }

    // earliest start on a day (for today: the next step after right now)
    function earliestStart(day) {
        if (!sameDay(day, today)) return dayStart;
        var now = new Date();
        var nowMin = now.getHours() * 60 + now.getMinutes() + 1;
        var rounded = Math.ceil(nowMin / step) * step;
        return Math.max(dayStart, rounded);
    }

    // returns the booked session that overlaps [start, start + length), or null
    function findClash(day, start) {
        var end = start + lengthMinutes();
        var busy = busyByDay[dayKey(day)] || [];
        for (var i = 0; i < busy.length; i++) {
            if (busy[i][0] < end && start < busy[i][1]) return busy[i];
        }
        return null;
    }

    // why a start time doesn't work (or null if it's fine)
    function problemWith(day, start) {
        if (start < earliestStart(day)) {
            return sameDay(day, today) && start >= dayStart ? 'That time has already passed today.' : 'Sessions start at ' + niceTime(dayStart) + ' at the earliest.';
        }
        if (start > latestStart()) return 'This would end after ' + niceTime(dayEnd) + '. Pick an earlier time or a shorter session.';
        var clash = findClash(day, start);
        if (clash) return 'The tutor is booked from ' + niceTime(clash[0]) + ' to ' + niceTime(clash[1]) + '.';
        return null;
    }

    function firstFreeStart(day) {
        for (var t = earliestStart(day); t <= latestStart(); t += step) {
            if (!findClash(day, t)) return t;
        }
        return null;
    }

    function isDayBookable(day) {
        if (day < today || day > lastDay) return false;
        return firstFreeStart(day) !== null;
    }

    // ---- month calendar ----
    function drawMonth() {
        title.textContent = monthNames[shownMonth.getMonth()] + ' ' + shownMonth.getFullYear();

        prevBtn.disabled = shownMonth.getFullYear() === today.getFullYear() && shownMonth.getMonth() === today.getMonth();
        var nextMonth = new Date(shownMonth.getFullYear(), shownMonth.getMonth() + 1, 1);
        nextBtn.disabled = nextMonth > lastDay;

        grid.innerHTML = '';
        for (var i = 0; i < 7; i++) {
            var head = document.createElement('div');
            head.className = 'kt-picker-dayname';
            head.textContent = dayNames[i];
            grid.appendChild(head);
        }

        // empty boxes before the 1st of the month
        for (var e = 0; e < shownMonth.getDay(); e++) {
            grid.appendChild(document.createElement('div'));
        }

        var daysInMonth = new Date(shownMonth.getFullYear(), shownMonth.getMonth() + 1, 0).getDate();
        for (var n = 1; n <= daysInMonth; n++) {
            var day = new Date(shownMonth.getFullYear(), shownMonth.getMonth(), n);
            var btn = document.createElement('button');
            btn.type = 'button';
            btn.className = 'kt-picker-day';
            btn.textContent = n;
            if (sameDay(day, today)) btn.classList.add('today');
            if (sameDay(day, selectedDay)) btn.classList.add('selected');
            if (!isDayBookable(day)) {
                btn.disabled = true;
            } else {
                btn.addEventListener('click', makeDayClick(day));
            }
            grid.appendChild(btn);
        }
    }

    function makeDayClick(day) {
        return function () {
            selectedDay = day;
            // keep the time they had if it still works on the new day, if not use the first free time
            if (startMin === null || problemWith(day, startMin)) {
                startMin = firstFreeStart(day);
            }
            drawMonth();
            updateTime();
        };
    }

    // ---- start time (box + slider + timeline) ----
    function setStart(minutes) {
        // snap to the 5 minute steps and keep it inside the day
        minutes = Math.round(minutes / step) * step;
        if (minutes < dayStart) minutes = dayStart;
        if (minutes > latestStart()) minutes = latestStart();
        startMin = minutes;
        updateTime();
    }

    function updateTime() {
        if (!selectedDay) {
            timeArea.hidden = true;
            dayHint.hidden = false;
            input.value = '';
            showChosen(false);
            return;
        }
        timeArea.hidden = false;
        dayHint.hidden = true;

        // slider and time box limits
        slider.min = dayStart;
        slider.max = latestStart();
        slider.step = step;
        slider.value = startMin;
        timeBox.min = toHHMM(dayStart);
        timeBox.max = toHHMM(latestStart());
        timeBox.value = toHHMM(startMin);
        endText.textContent = 'to ' + niceTime(startMin + lengthMinutes());

        drawTimeline();

        var problem = problemWith(selectedDay, startMin);
        if (problem) {
            statusText.className = 'kt-time-status bad';
            statusText.textContent = problem;
            input.value = '';
            showChosen(false);
        } else {
            statusText.className = 'kt-time-status good';
            statusText.textContent = 'This time is available.';
            input.value = dayKey(selectedDay) + 'T' + toHHMM(startMin);
            if (errorText) errorText.textContent = '';
            showChosen(true);
        }
    }

    // the bar that shows the whole day (8 AM - 8 PM)
    function drawTimeline() {
        var total = dayEnd - dayStart;
        timeline.innerHTML = '';

        // grey blocks = tutor is busy
        var busy = busyByDay[dayKey(selectedDay)] || [];
        for (var i = 0; i < busy.length; i++) {
            timeline.appendChild(makeBlock('busy', busy[i][0], busy[i][1], total));
        }

        // the time that already passed today
        var earliest = earliestStart(selectedDay);
        if (earliest > dayStart) {
            timeline.appendChild(makeBlock('past', dayStart, Math.min(earliest, dayEnd), total));
        }

        // the chosen session (red if it clashes)
        var chosenBlock = makeBlock('chosen', startMin, startMin + lengthMinutes(), total);
        if (problemWith(selectedDay, startMin)) chosenBlock.classList.add('clash');
        timeline.appendChild(chosenBlock);

        // labels every 3 hours
        timelineLabels.innerHTML = '';
        for (var t = dayStart; t <= dayEnd; t += 180) {
            var label = document.createElement('span');
            label.style.left = ((t - dayStart) / total * 100) + '%';
            var h = Math.floor(t / 60);
            label.textContent = (h % 12 === 0 ? 12 : h % 12) + (h < 12 ? ' AM' : ' PM');
            timelineLabels.appendChild(label);
        }
    }

    function makeBlock(kind, from, to, total) {
        var block = document.createElement('div');
        block.className = 'kt-timeline-block ' + kind;
        block.style.left = ((from - dayStart) / total * 100) + '%';
        block.style.width = ((to - from) / total * 100) + '%';
        return block;
    }

    function showChosen(ok) {
        if (!ok) {
            chosen.textContent = '';
            chosen.classList.remove('show');
            return;
        }
        var length = lengthMinutes();
        var text = dayNames[selectedDay.getDay()] + ', ' + monthNames[selectedDay.getMonth()].substring(0, 3) + ' ' +
            selectedDay.getDate() + ' · ' + niceTime(startMin) + ' – ' + niceTime(startMin + length);
        text += ' (' + durationLabel(length) + ')';
        if (rate > 0) {
            var total = Math.round(rate * length / 60 * 100) / 100; // round to centavos
            text += ' · Total ₱' + (total % 1 === 0 ? total : total.toFixed(2));
        }
        chosen.innerHTML = '<i class="bi bi-calendar-check"></i> ';
        chosen.appendChild(document.createTextNode(text));
        chosen.classList.add('show');
    }

    // ---- events ----
    slider.addEventListener('input', function () {
        setStart(parseInt(slider.value));
    });

    // typing in the time box (wait until it's a full time like "10:30")
    timeBox.addEventListener('change', function () {
        if (timeBox.value) setStart(toMinutes(timeBox.value));
    });

    // when the length changes, the start time might not fit anymore
    function lengthChanged() {
        durationText.textContent = durationLabel(lengthMinutes());

        // highlight the quick pick button that matches (if any)
        for (var c = 0; c < durationChips.length; c++) {
            var matches = parseInt(durationChips[c].dataset.minutes) === lengthMinutes();
            durationChips[c].classList.toggle('active', matches);
        }

        if (selectedDay) {
            if (startMin > latestStart()) startMin = latestStart();
            // if the longer session clashes now, jump to the first time that works
            if (problemWith(selectedDay, startMin)) {
                var free = firstFreeStart(selectedDay);
                if (free !== null) startMin = free;
            }
        }
        drawMonth();
        updateTime();
    }

    durationSlider.addEventListener('input', lengthChanged);

    for (var i = 0; i < durationChips.length; i++) {
        durationChips[i].addEventListener('click', function () {
            durationSlider.value = this.dataset.minutes;
            lengthChanged();
        });
    }

    prevBtn.addEventListener('click', function () {
        shownMonth.setMonth(shownMonth.getMonth() - 1);
        drawMonth();
    });
    nextBtn.addEventListener('click', function () {
        shownMonth.setMonth(shownMonth.getMonth() + 1);
        drawMonth();
    });

    // don't send the form without a good time
    var form = document.getElementById('booking-form');
    if (form) {
        form.addEventListener('submit', function (e) {
            if (!input.value) {
                e.preventDefault();
                if (errorText) {
                    errorText.textContent = selectedDay
                        ? 'That start time doesn\'t work. Move the slider to a free time.'
                        : 'Pick a date and time on the calendar.';
                }
            }
        });
    }

    // The validation plugin gives an error on time boxes with a "step", so tell it to skip ours.
    // (we already check the time ourselves in problemWith)
    $(function () {
        var validator = $('#booking-form').data('validator');
        if (validator) validator.settings.ignore = ':hidden, #start-time';
    });

    lengthChanged(); // also draws the calendar and the time picker
})();
