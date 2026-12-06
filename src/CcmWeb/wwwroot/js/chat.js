// Chat polling (M12). No SignalR and no extra library: every screen asks the server for the
// messages newer than the last one it shows. The server formats the time and the status sentence,
// so this file never builds a sentence and never needs a resource key.
(function () {
    'use strict';

    // One bubble, built with createElement/textContent. The body comes from a customer, so it is
    // never inserted as HTML - that is the same rule the Razor views follow.
    function buildBubble(message) {
        var row = document.createElement('div');
        row.className = 'chat-row' + (message.mine ? ' mine' : '');

        var bubble = document.createElement('div');
        bubble.className = 'chat-bubble';

        var meta = document.createElement('div');
        meta.className = 'chat-meta';
        meta.textContent = message.senderName
            ? message.senderName + ' \u00b7 ' + (message.timeText || '')
            : (message.timeText || '');

        var text = document.createElement('div');
        text.className = 'chat-text';
        text.textContent = message.body;

        bubble.appendChild(meta);
        bubble.appendChild(text);
        row.appendChild(bubble);
        return row;
    }

    function initChat(root) {
        var list = root.querySelector('[data-chat-list]');
        var statusBox = root.querySelector('[data-chat-status]');
        var form = root.querySelector('[data-chat-form]');
        var pollUrl = root.getAttribute('data-poll-url');
        var interval = parseInt(root.getAttribute('data-interval'), 10) || 12000;
        var newMessageText = root.getAttribute('data-new-message') || '';
        var lastId = parseInt(root.getAttribute('data-last-id'), 10) || 0;
        var busy = false;

        if (!pollUrl || !list) { return; }

        function scrollToEnd() {
            list.scrollTop = list.scrollHeight;
        }

        // The empty hint is a server-rendered block; the first message replaces it.
        function clearEmptyHint() {
            var hint = list.querySelector('[data-chat-empty]');
            if (hint) { hint.remove(); }
        }

        function poll() {
            if (busy || document.hidden) { return; }
            busy = true;

            fetch(pollUrl + '?afterId=' + encodeURIComponent(lastId), {
                headers: { 'Accept': 'application/json' },
                credentials: 'same-origin'
            })
                .then(function (response) {
                    if (!response.ok) { throw new Error('HTTP ' + response.status); }
                    return response.json();
                })
                .then(function (data) {
                    if (!data) { return; }

                    var arrived = data.messages || [];
                    var incoming = false;

                    arrived.forEach(function (message) {
                        clearEmptyHint();
                        list.appendChild(buildBubble(message));
                        if (!message.mine) { incoming = true; }
                    });

                    if (arrived.length > 0) { scrollToEnd(); }
                    if (data.lastId) { lastId = data.lastId; }

                    if (statusBox && data.statusText) { statusBox.textContent = data.statusText; }

                    // The thread was handed over or closed while it was open: a reply form that no
                    // longer applies must disappear instead of failing on submit.
                    if (form && typeof data.canReply === 'boolean') {
                        form.classList.toggle('hidden', !data.canReply);
                    }

                    if (incoming && newMessageText && window.ccmToast) {
                        window.ccmToast(newMessageText, 'info');
                    }
                })
                .catch(function () {
                    // A failed poll is not an error the user must read: the next one will retry.
                })
                .finally(function () { busy = false; });
        }

        window.setInterval(poll, interval);

        // Coming back to the tab should not wait for the next tick.
        document.addEventListener('visibilitychange', function () {
            if (!document.hidden) { poll(); }
        });

        if (form) {
            form.addEventListener('submit', function (event) {
                var box = form.querySelector('[name="body"]');
                var text = box ? box.value.trim() : '';

                if (!text) {
                    event.preventDefault();
                    if (box) { box.focus(); }
                    return;
                }

                if (box) { box.value = text; }
            });
        }

        scrollToEnd();
    }

    // The inbox itself (not the thread): only the two tab counters, every 20 seconds.
    function initInboxCounters(root) {
        var url = root.getAttribute('data-poll-url');
        var interval = parseInt(root.getAttribute('data-interval'), 10) || 20000;
        var newText = root.getAttribute('data-new-message') || '';
        var previous = null;
        var busy = false;

        if (!url) { return; }

        function setCount(name, value) {
            var node = root.querySelector('[data-tab-count="' + name + '"]');
            if (node && typeof value === 'number') { node.textContent = String(value); }
        }

        function poll() {
            if (busy || document.hidden) { return; }
            busy = true;

            fetch(url, { headers: { 'Accept': 'application/json' }, credentials: 'same-origin' })
                .then(function (response) {
                    if (!response.ok) { throw new Error('HTTP ' + response.status); }
                    return response.json();
                })
                .then(function (data) {
                    if (!data) { return; }

                    setCount('waiting', data.waiting);
                    setCount('mine', data.mine);

                    if (previous !== null && data.waiting > previous && newText && window.ccmToast) {
                        window.ccmToast(newText, 'info');
                    }

                    previous = data.waiting;
                })
                .catch(function () { })
                .finally(function () { busy = false; });
        }

        window.setInterval(poll, interval);
        document.addEventListener('visibilitychange', function () {
            if (!document.hidden) { poll(); }
        });
    }

    // The "start a conversation" dialog and its customer lookup (/customers/suggest).
    function initStartDialog() {
        var dialog = document.getElementById('startChatDialog');
        if (!dialog) { return; }

        document.querySelectorAll('[data-open-start]').forEach(function (button) {
            button.addEventListener('click', function () { dialog.showModal(); });
        });

        document.querySelectorAll('[data-close-start]').forEach(function (button) {
            button.addEventListener('click', function () { dialog.close(); });
        });

        var wrap = dialog.querySelector('[data-customer-lookup-wrap]');
        if (!wrap) { return; }

        var box = wrap.querySelector('[data-customer-lookup]');
        var hidden = wrap.querySelector('[data-customer-id]');
        var results = wrap.querySelector('[data-customer-results]');
        var suggestUrl = box.getAttribute('data-suggest-url') || '/customers/suggest';
        var emptyText = box.getAttribute('data-empty') || '';
        var timer = null;

        function hide() {
            results.classList.add('hidden');
            results.innerHTML = '';
        }

        function render(items) {
            results.innerHTML = '';

            if (!items || items.length === 0) {
                var empty = document.createElement('li');
                empty.className = 'suggest-empty';
                empty.textContent = emptyText;
                results.appendChild(empty);
                results.classList.remove('hidden');
                return;
            }

            items.forEach(function (item) {
                var li = document.createElement('li');
                li.className = 'suggest-item';
                li.setAttribute('role', 'option');

                var name = document.createElement('span');
                name.className = 'suggest-name';
                name.textContent = item.customerName;

                var type = document.createElement('span');
                type.className = 'suggest-type';
                type.textContent = item.customerTypeLabel || '';

                li.appendChild(name);
                li.appendChild(type);

                li.addEventListener('click', function () {
                    box.value = item.customerName;
                    if (hidden) { hidden.value = String(item.customerId); }
                    hide();
                });

                results.appendChild(li);
            });

            results.classList.remove('hidden');
        }

        box.addEventListener('input', function () {
            // Typing invalidates the choice: the hidden id must match what is on screen.
            if (hidden) { hidden.value = ''; }

            var term = box.value.trim();
            if (timer) { window.clearTimeout(timer); }

            if (term.length < 2) { hide(); return; }

            timer = window.setTimeout(function () {
                fetch(suggestUrl + '?q=' + encodeURIComponent(term), {
                    headers: { 'Accept': 'application/json' },
                    credentials: 'same-origin'
                })
                    .then(function (response) { return response.ok ? response.json() : []; })
                    .then(render)
                    .catch(hide);
            }, 250);
        });

        document.addEventListener('click', function (event) {
            if (!wrap.contains(event.target)) { hide(); }
        });
    }

    document.addEventListener('DOMContentLoaded', function () {
        document.querySelectorAll('[data-chat]').forEach(initChat);
        document.querySelectorAll('[data-inbox-poll]').forEach(initInboxCounters);
        initStartDialog();
    });
})();
