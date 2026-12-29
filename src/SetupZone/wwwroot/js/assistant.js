(() => {
    const panel = document.getElementById('assistant');
    const open = document.getElementById('assistant-open');
    const form = document.getElementById('assistant-form');
    const input = document.getElementById('assistant-question');
    const send = form.querySelector('button');
    const log = document.getElementById('assistant-log');
    const flow = panel.querySelector('.assistant-flow');
    const typing = document.getElementById('assistant-typing');
    const ideas = document.getElementById('assistant-ideas');
    const welcome = panel.querySelector('.assistant-welcome');
    const history = document.getElementById('chat-history');
    const select = document.getElementById('chat-select');
    const edit = document.getElementById('chat-edit');
    const feedback = document.getElementById('chat-feedback');
    let conversationId = null;
    let context = null;
    let busy = false;
    const labels = {
        'Compare': ['مقارنة', 'השוואה'], 'Price': ['السعر', 'מחיר'], 'Stock': ['المخزون', 'מלאי'],
        'Details': ['التفاصيل', 'פרטים'], 'Recommended': ['موصى به', 'מומלץ'],
        'View Product': ['عرض المنتج', 'צפייה במוצר'], 'in stock': ['متوفر', 'במלאי'],
        'Out of stock': ['نفد المخزون', 'אזל מהמלאי'], 'Not specified': ['غير مذكور', 'לא צוין'],
        'Screen size': ['حجم الشاشة', 'גודל מסך'], 'Resolution': ['الدقة', 'רזולוציה'],
        'Panel': ['اللوحة', 'סוג פאנל'], 'Ports': ['المنافذ', 'חיבורים'], 'Shape': ['الشكل', 'צורה'],
        'Refresh rate': ['معدل التحديث', 'קצב רענון'], 'Response time': ['زمن الاستجابة', 'זמן תגובה'],
        'Aspect ratio': ['نسبة العرض', 'יחס תצוגה'], 'Polling rate': ['معدل الاستطلاع', 'קצב דגימה'],
        'Connection': ['الاتصال', 'קישוריות'], 'Weight': ['الوزن', 'משקל'], 'Color': ['اللون', 'צבע'],
        'Layout': ['التخطيط', 'פריסה'], 'Key type': ['نوع المفاتيح', 'סוג מקשים'],
        'Switches': ['المفاتيح', 'מתגים'], 'Sensitivity': ['الحساسية', 'רגישות'],
        'Lighting': ['الإضاءة', 'תאורה'], 'Controls': ['التحكم', 'בקרה'],
        'Battery life': ['عمر البطارية', 'חיי סוללה'], 'Microphone': ['الميكروفون', 'מיקרופון'],
        'Brightness': ['السطوع', 'בהירות'], 'Contrast ratio': ['التباين', 'יחס ניגודיות'],
        'Latency': ['التأخير', 'השהיה'], 'Input lag': ['تأخير الإدخال', 'השהיית קלט'],
        'Viewing angle': ['زاوية المشاهدة', 'זווית צפייה'],
        'Noise control': ['عزل الضوضاء', 'סינון רעשים'], 'Drivers': ['وحدات الصوت', 'דרייברים'],
        'Armrests': ['مساند الذراعين', 'משענות יד'], 'Headrest': ['مسند الرأس', 'משענת ראש'],
        'Lumbar support': ['دعم أسفل الظهر', 'תמיכה בגב התחתון'], 'Backrest': ['مسند الظهر', 'משענת גב'],
        'Adjustment': ['التعديل', 'כוונון'], 'Recording': ['التسجيل', 'הקלטה'],
        'Pickup pattern': ['نمط الالتقاط', 'דפוס קליטה'], 'Power': ['الطاقة', 'הספק'], 'Other': ['أخرى', 'אחר'],
        'Confirm': ['تأكيد', 'אישור'], 'Cancel': ['إلغاء', 'ביטול'], 'Checking…': ['جارٍ التحقق…', 'בודק…'],
        'Confirmed': ['تمت الإضافة إلى السلة.', 'נוסף לסל.'], 'Cancelled': ['تم الإلغاء.', 'בוטל.'],
        'Expired': ['اطلب عرضًا جديدًا.', 'בקשו הצעה חדשה.']
    };
    function label(lang, key) {
        if (!lang || lang === 'en') return key;
        return labels[key]?.[lang === 'ar' ? 0 : 1] || key;
    }
    function direction(node, language) {
        node.lang = language;
        node.dir = language === 'en' ? 'ltr' : 'rtl';
    }
    const money = new Intl.NumberFormat('en-US', { maximumFractionDigits: 2 });

    open.addEventListener('click', () => {
        panel.showModal();
        open.setAttribute('aria-expanded', 'true');
        input.focus();
        if (history && !select.options.length) historyTask(refreshList);
    });
    document.getElementById('assistant-close').addEventListener('click', () => panel.close());
    panel.addEventListener('close', () => {
        open.setAttribute('aria-expanded', 'false');
        open.focus({ preventScroll: true });
    });
    panel.addEventListener('click', event => {
        const box = panel.getBoundingClientRect();
        if (event.target === panel && (event.clientX < box.left || event.clientX > box.right ||
            event.clientY < box.top || event.clientY > box.bottom)) panel.close();
    });
    ideas.addEventListener('click', event => {
        if (event.target.matches('button')) {
            input.value = event.target.textContent;
            form.requestSubmit();
        }
    });
    input.addEventListener('keydown', event => {
        if (event.key === 'Enter' && !event.shiftKey && !event.isComposing) {
            event.preventDefault();
            form.requestSubmit();
        }
    });
    input.addEventListener('input', resizeInput);
    function resizeInput() {
        input.style.height = 'auto';
        input.style.height = input.scrollHeight + 'px';
    }

    function element(tag, className, text) {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (text !== undefined) node.textContent = text;
        return node;
    }

    function photo(product) {
        const frame = element('div', 'sz-photo');
        if (product.imageTile !== null) frame.dataset.tile = product.imageTile;
        if (product.imagePath) {
            const img = element('img');
            img.src = product.imagePath;
            img.alt = product.name;
            frame.append(img);
        }
        return frame;
    }

    function price(product) {
        const line = element('div', 'assistant-price');
        if (product.originalPrice !== null)
            line.append(element('s', '', '₪' + money.format(product.originalPrice)));
        line.append(element('strong', '', '₪' + money.format(product.price)));
        return line;
    }

    function stock(product, lang) {
        return product.stock > 0 ? element('span', 'assistant-stock', product.stock + ' ' + label(lang, 'in stock'))
            : element('span', 'assistant-sold', label(lang, 'Out of stock'));
    }

    function link(product, lang) {
        const anchor = element('a', 'assistant-link', label(lang, 'View Product'));
        anchor.href = '/Products/Details/' + product.id;
        return anchor;
    }

    function card(product, lang) {
        const article = element('article', 'assistant-card');
        const info = element('div');
        info.append(element('h4', '', product.name), price(product), stock(product, lang));
        article.append(photo(product), info,
            element('p', 'assistant-specs', product.specifications.join(' · ') || 'Specifications unavailable'),
            element('p', '', product.reason), link(product, lang));
        return article;
    }

    function comparison({ products, rows, recommendedId, language }) {
        const table = element('table', 'assistant-comparison');
        table.setAttribute('aria-label', 'Product comparison');
        const header = table.createTHead().insertRow();
        header.append(element('th', '', label(language, 'Compare')));
        for (const product of products) {
            const heading = element('th');
            heading.scope = 'col';
            heading.append(photo(product), product.name);
            if (product.id === recommendedId)
                heading.append(element('span', 'assistant-pick', label(language, 'Recommended')));
            header.append(heading);
        }
        const body = table.createTBody();
        function row(title, values, different = false) {
            const tr = body.insertRow();
            if (different) tr.className = 'assistant-difference';
            const heading = element('th', '', label(language, title));
            heading.scope = 'row';
            tr.append(heading);
            for (const value of values) {
                const cell = tr.insertCell();
                if (value === 'Not specified') cell.className = 'assistant-missing';
                cell.append(value === 'Not specified' ? label(language, value) : value);
            }
        }
        const [a, b] = products;
        row('Price', products.map(price), a.price !== b.price);
        row('Stock', products.map(p => stock(p, language)), a.stock !== b.stock);
        for (const spec of rows) row(spec.label, [spec.left, spec.right], spec.left !== spec.right);
        row('Details', products.map(p => link(p, language)));
        return table;
    }

    const verification = { RequestVerificationToken: form.elements.__RequestVerificationToken.value };

    function setBusy(value) {
        busy = value;
        send.disabled = value;
        if (!history) return;
        for (const control of history.querySelectorAll('button, select, input')) control.disabled = value;
        for (const id of ['chat-rename', 'chat-delete'])
            document.getElementById(id).disabled = value || !conversationId;
    }

    async function historyTask(task) {
        if (busy) return;
        setBusy(true);
        feedback.textContent = 'Loading…';
        try {
            await task();
            feedback.textContent = '';
        } catch {
            feedback.textContent = 'Could not load this chat. Refresh and try again.';
            select.value = conversationId || '';
        } finally { setBusy(false); }
    }

    async function chats(action = '', body) {
        const response = await fetch('/Conversations' + action, {
            method: body ? 'POST' : 'GET', headers: verification, body,
            redirect: 'error', signal: AbortSignal.timeout(10000)
        });
        if (!response.ok) throw new Error('Conversation unavailable');
        return response.headers.get('content-type')?.includes('json') ? response.json() : null;
    }

    async function refreshList() {
        const list = await chats();
        select.replaceChildren(new Option(list.length ? 'New chat' : 'No saved chats', ''));
        for (const item of list) select.add(new Option(item.title, item.id));
        select.value = conversationId || '';
    }

    function proposal(reply, data, id, state) {
        const product = data.products[0];
        const summary = element('strong', 'proposal-summary',
            data.quantity + ' × ₪' + money.format(product.price) + ' = ₪' + money.format(data.total));
        const actions = element('div', 'proposal-actions');
        const status = element('p', 'proposal-status');
        status.setAttribute('role', 'status');
        reply.append(summary, actions, status);
        function finish(result, error) {
            actions.replaceChildren();
            status.textContent = error || (data.language === 'en' ? ({ Confirmed: 'Added to cart.', Cancelled: 'Cancelled.',
                Expired: 'This offer changed. Ask for a new proposal.' })[result] : label(data.language, result));
        }
        if (state !== 'Pending') return finish(state);
        for (const decision of ['Confirm', 'Cancel']) {
            const button = element('button', '', label(data.language, decision));
            button.type = 'button';
            button.onclick = async () => {
                if (busy) return;
                setBusy(true);
                for (const control of actions.children) control.disabled = true;
                status.textContent = label(data.language, 'Checking…');
                try {
                    const result = await chats('/Decide/' + id, new URLSearchParams({ decision }));
                    for (const count of document.querySelectorAll('.cart-count')) count.textContent = result.count;
                    finish(result.state, result.error);
                } catch {
                    status.textContent = 'Could not verify this action. Reopen the chat and check your cart.';
                    for (const control of actions.children) control.disabled = false;
                } finally { setBusy(false); }
            };
            actions.append(button);
        }
    }

    function render(reply, data, id = data.messageId, state = 'Pending') {
        direction(reply, data.language);
        reply.append(element('p', '', data.message));
        if (data.comparison) reply.append(comparison(data));
        else for (const product of data.products) reply.append(card(product, data.language));
        if (data.quantity) proposal(reply, data, id, state);
    }

    async function showConversation(id) {
        const rows = id ? await chats('/Messages/' + id) : [];
        conversationId = id;
        edit.hidden = true;
        log.replaceChildren();
        welcome.hidden = rows.length > 0;
        ideas.hidden = rows.length > 0;
        if (rows.length) log.append(element('small', 'assistant-specs', 'Saved replies reflect prices and stock at the time.'));
        for (const row of rows) {
            const reply = element('div', 'assistant-reply');
            render(reply, row.answer, row.messageId, row.cartDecision);
            const bubble = element('p', 'assistant-user', row.question);
            bubble.dir = 'auto';
            log.append(bubble, reply);
        }
        flow.scrollTop = flow.scrollHeight;
        input.focus();
    }

    if (history) {
        select.onchange = () => historyTask(() => showConversation(Number(select.value) || null));
        document.getElementById('chat-new').onclick = () => historyTask(async () => {
            const item = await chats('/Create', new FormData());
            await showConversation(item.id);
            await refreshList();
        });
        const title = edit.querySelector('input');
        function editChat(remove) {
            edit.hidden = false;
            title.hidden = remove;
            title.required = !remove;
            title.value = select.selectedOptions[0].text;
            edit.querySelector('span').hidden = !remove;
            edit.querySelector('button').textContent = remove ? 'Delete' : 'Save';
            if (!remove) title.select();
        }
        document.getElementById('chat-rename').onclick = () => editChat(false);
        document.getElementById('chat-delete').onclick = () => editChat(true);
        edit.querySelector('[type=button]').onclick = () => { edit.hidden = true; };
        edit.onsubmit = event => {
            event.preventDefault();
            historyTask(async () => {
                if (title.hidden) {
                    await chats('/Delete/' + conversationId, new FormData());
                    await showConversation(null);
                } else {
                    if (!title.value.trim()) throw new Error('Missing title');
                    await chats('/Rename/' + conversationId, new URLSearchParams({ title: title.value }));
                }
                edit.hidden = true;
                await refreshList();
            });
        };
    }

    form.addEventListener('submit', async event => {
        event.preventDefault();
        const question = input.value.trim();
        if (!question || send.disabled) return;
        ideas.hidden = true;
        const language = /[ء-ي]/.test(question) ? 'ar' : /[א-ת]/.test(question) ? 'he' : 'en';
        const bubble = element('p', 'assistant-user', question);
        direction(bubble, language);
        log.append(bubble);
        if (edit) edit.hidden = true;
        input.value = '';
        resizeInput();
        input.focus();
        setBusy(true);
        typing.hidden = false;
        typing.lastChild.textContent = language === 'ar' ? ' جارٍ فحص المنتجات…' :
            language === 'he' ? ' בודק את הקטלוג…' : ' Checking the catalog…';
        flow.scrollTop = flow.scrollHeight;
        const reply = element('div', 'assistant-reply');
        direction(reply, language);
        try {
            const response = await fetch(form.action, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': form.elements.__RequestVerificationToken.value
                },
                body: JSON.stringify({ question, conversationId, context }),
                signal: AbortSignal.timeout(22000)
            });
            const data = await response.json().catch(() => null);
            if (!response.ok || !data?.message) {
                reply.classList.add('assistant-error');
                reply.textContent = response.status === 429 && language !== 'en'
                    ? (language === 'ar' ? 'حاول بعد دقيقة.' : 'נסו שוב בעוד דקה.')
                    : data?.message || 'Please refresh the page and try again.';
            } else {
                context = data.context;
                render(reply, data);
                if (history && data.conversationId) {
                    conversationId = data.conversationId;
                    await refreshList().catch(() => { feedback.textContent = 'Refresh to reload saved chats.'; });
                }
            }
        } catch {
            reply.classList.add('assistant-error');
            reply.textContent = language === 'ar' ? 'تعذّر الاتصال. حاول مرة أخرى.' :
                language === 'he' ? 'אין חיבור. נסו שוב.' : 'I couldn’t connect. Check your connection and try again.';
        } finally {
            typing.hidden = true;
            setBusy(false);
            log.append(reply);
            flow.scrollTop = reply.offsetTop - 12;
        }
    });
})();
