namespace Espalier;

/// <summary>
/// What runs in the browser. The page is drawn by the program, and the script keeps it current without loading it
/// again: it asks for the same page, and changes only what differs. A section that was opened stays open, the place on
/// the page stays, and what is being written is never touched.
/// </summary>
static partial class Ask
{
    const string Script = """
        (() => {
        // Kept in the browser, under the application's name: two applications may be opened at the same address one after the other.
        const app = document.body.dataset.app + ' ';
        const store = (where, key, value) => { try { if (value === undefined) return where.getItem(app + key); if (value === null) where.removeItem(app + key); else where.setItem(app + key, value); } catch (e) { } return null; };
        const asked = new URLSearchParams(location.search), here = document.body.dataset.at || location.pathname;
        // What was just recorded is said once, so it is taken off the address. A search or a filter stays on it.
        if (asked.has('done')) {
          asked.delete('done');
          history.replaceState(null, '', location.pathname + (asked.toString() ? '?' + asked : '') + location.hash);
        }
        const address = () => here + (document.body.dataset.at && here !== location.pathname ? '' : location.search);

        // ---- what a person is writing. It is kept in the browser until it is sent, whatever page they go to in between.
        const touched = new Set();
        const name = f => 'form ' + f.getAttribute('action') + ' ' + [...f.querySelectorAll('input[type=hidden]')].filter(i => i.name !== 'token').map(i => i.name + '=' + i.value).join('&');
        const fields = f => [...f.elements].filter(e => e.name && !/^(hidden|submit|button)$/.test(e.type));
        const draft = f => 'draft ' + name(f);
        const remember = f => store(sessionStorage, draft(f), JSON.stringify(fields(f).map(e => /^(checkbox|radio)$/.test(e.type) ? e.checked : e.value)));
        const recall = f => {
          if (f.method !== 'post' || touched.has(f)) return;
          const had = store(sessionStorage, draft(f));
          if (!had) return;
          const all = fields(f), was = JSON.parse(had);
          if (was.length !== all.length) return;
          all.forEach((e, i) => { if (/^(checkbox|radio)$/.test(e.type)) e.checked = was[i]; else e.value = was[i]; });
          touched.add(f);
          for (let d = f.closest('details'); d; d = d.parentElement.closest('details')) d.open = true;
        };
        document.addEventListener('input', e => {
          // A time that is set is the choice it belongs to: it was passed over where that choice was not ticked as well.
          const choice = /^(time|datetime-local)$/.test(e.target.type) && e.target.closest('label')?.querySelector('input[type=radio]');
          if (choice) choice.checked = true;
          const f = e.target.form; if (f && f.method === 'post') { touched.add(f); remember(f); }
        });
        document.addEventListener('submit', e => { store(sessionStorage, draft(e.target), null); touched.delete(e.target); });

        // ---- the sections of the list, and who the questions are for, stay as they were left from page to page.
        const opened = () => { try { return JSON.parse(store(sessionStorage, 'open') || '{}'); } catch (e) { return {}; } };
        const reopen = () => { const was = opened(); document.querySelectorAll('details[data-keep]').forEach(d => { if (d.dataset.keep in was && !d.querySelector('.cur')) d.open = was[d.dataset.keep]; }); };
        document.addEventListener('toggle', e => {
          if (!e.target.dataset?.keep) return;
          const was = opened(); was[e.target.dataset.keep] = e.target.open; store(sessionStorage, 'open', JSON.stringify(was));
        }, true);
        const list = document.getElementById('points');
        const seat = () => {
          const pick = document.getElementById('seats');
          if (!pick) return;
          let to = store(localStorage, 'seat') || '';
          if (![...pick.querySelectorAll('button')].some(b => b.value === to)) to = '';
          pick.querySelectorAll('button').forEach(b => b.setAttribute('aria-pressed', b.value === to));
          document.querySelectorAll('#points [data-for]').forEach(s => { s.hidden = to !== '' && s.dataset.for !== to; });
          // A group that holds nothing for that seat is not shown, but for the one that is open now.
          document.querySelectorAll('#points > details, #points > .group').forEach(g => {
            const parts = [...g.querySelectorAll('[data-for]')];
            g.hidden = to !== '' && parts.length > 0 && parts.every(s => s.hidden) && !g.querySelector('a.cur');
          });
        };
        document.addEventListener('click', e => { const b = e.target.closest?.('#seats button'); if (b) { store(localStorage, 'seat', b.value); seat(); } });
        if (list) list.addEventListener('scroll', () => store(sessionStorage, 'place', list.scrollTop));

        // ---- what is new. It stays until it is opened or put away, on every page, and each line opens what it names.
        const told = () => { try { return JSON.parse(store(localStorage, 'told') || 'null'); } catch (e) { return null; } };
        const news = () => [...document.querySelectorAll('#news-list a')].map(a => ({ key: a.dataset.key, href: a.getAttribute('href'), text: a.textContent }));
        const putAway = keys => store(localStorage, 'told', JSON.stringify([...new Set([...(told() || []), ...keys])].slice(-500)));
        const card = document.createElement('div');
        card.id = 'news'; card.hidden = true; card.setAttribute('role', 'status'); card.dataset.mine = '1';
        document.body.append(card);
        let changed = '';
        const say = () => {
          const all = news();
          if (told() === null) putAway(all.map(n => n.key));
          putAway(all.filter(n => n.href === here).map(n => n.key));
          const known = new Set(told() || []), fresh = all.filter(n => !known.has(n.key));
          card.replaceChildren();
          card.hidden = fresh.length === 0 && !changed;
          const put = (tag, text, more) => { const e = document.createElement(tag); e.textContent = text; Object.assign(e, more); card.append(e); return e; };
          if (changed) {
            put('p', changed);
            put('a', 'See it as it is now', { href: address() });
          }
          if (fresh.length) {
            put('b', fresh.length === 1 ? 'Ready for you' : fresh.length + ' things are ready for you');
            fresh.slice(0, 4).forEach(n => put('a', n.text, { href: n.href, onclick: () => putAway([n.key]) }));
            if (fresh.length > 4) put('a', 'All of them', { href: '/now', onclick: () => putAway(fresh.map(n => n.key)) });
          }
          put('button', 'Put this away', { type: 'button', className: 'quiet', onclick: () => { putAway(fresh.map(n => n.key)); changed = ''; say(); } });
          return fresh;
        };
        // The same from the browser, when the page is not in view. It stays up, and a click on it opens what it names.
        const allowed = () => 'Notification' in window && Notification.permission === 'granted' && store(localStorage, 'notice') === 'on';
        const shown = new Set();
        const notify = fresh => {
          const now = fresh.filter(n => !shown.has(n.key));
          fresh.forEach(n => shown.add(n.key));
          if (!now.length || !document.hidden || !allowed()) return;
          const n = new Notification(document.querySelector('.app').textContent, { body: now.length === 1 ? now[0].text : now.length + ' things are ready for you. First: ' + now[0].text, tag: 'espalier ' + location.host, requireInteraction: true });
          n.onclick = () => { window.focus(); n.close(); putAway([now[0].key]); location.href = now[0].href; };
        };
        const offer = () => {
          const box = document.getElementById('notice');
          if (!box || !('Notification' in window)) return;
          const b = box.querySelector('button'), show = () => { b.textContent = allowed() ? 'Stop telling me in the browser' : 'Tell me in the browser when something new waits on me'; };
          b.onclick = async () => {
            store(localStorage, 'notice', allowed() ? 'off' : 'on');
            if (store(localStorage, 'notice') === 'on' && await Notification.requestPermission() !== 'granted')
              box.querySelector('.why').textContent = ' The browser does not allow notices from this page. It can be changed in the browser, beside the address.';
            show();
          };
          show(); box.hidden = false;
        };

        // ---- clocks and bars, kept counting.
        const tick = () => {
          document.querySelectorAll('[data-since]').forEach(e => {
            const t = Date.parse(e.dataset.since);
            if (isNaN(t)) return;
            const s = Math.max(0, Math.floor((Date.now() - t) / 1000));
            e.textContent = s < 60 ? s + ' s' : Math.floor(s / 60) + ' min ' + (s % 60) + ' s';
          });
          // How long a call has run against the usual for its role on its model. Past twice the usual it says so.
          document.querySelectorAll('.took[data-usual]').forEach(b => {
            const t = Date.parse(b.dataset.from), u = +b.dataset.usual;
            if (isNaN(t) || !u) return;
            const s = Math.max(0, (Date.now() - t) / 1000), most = Math.max(s, u) * 1.15;
            b.querySelector('i').style.width = (s / most * 100) + '%';
            b.querySelector('u').style.left = (u / most * 100) + '%';
            b.classList.toggle('long', s > 2 * u);
            const over = b.parentElement.querySelector('.over');
            if (over) over.hidden = s <= 2 * u;
          });
        };
        // "/" goes to the search box, except while something is being written.
        document.addEventListener('keydown', e => {
          if (e.key !== '/' || e.ctrlKey || e.metaKey || e.altKey || /^(INPUT|TEXTAREA|SELECT)$/.test(document.activeElement?.tagName ?? '')) return;
          const find = document.getElementById('find');
          if (find) { e.preventDefault(); find.focus(); }
        });

        // ---- the page as it is now, put in place of the page as it was, part by part.
        const key = n => {
          if (n.nodeType !== 1) return '';
          if (n.id) return '#' + n.id;
          if (n.dataset.keep) return 'keep ' + n.dataset.keep;
          if (n.dataset.for !== undefined) return 'for ' + n.dataset.for;
          if (n.matches('form')) return name(n);
          if (n.matches('details')) return 'details ' + (n.querySelector('summary')?.textContent ?? '').replace(/\d+/g, '');
          if (n.matches('li, tr')) return n.querySelector('a[href]')?.getAttribute('href') ?? '';
          return '';
        };
        const like = (a, b) => a.nodeType === b.nodeType && a.nodeName === b.nodeName && key(a) === key(b);
        const attributes = (a, b) => {
          const own = a.matches('details') ? ['open'] : [];
          for (const x of [...a.attributes]) if (!b.hasAttribute(x.name) && !own.includes(x.name)) a.removeAttribute(x.name);
          for (const x of b.attributes) if (!own.includes(x.name) && a.getAttribute(x.name) !== x.value) a.setAttribute(x.name, x.value);
        };
        const update = (a, b) => {
          if (a.nodeType !== 1) { if (a.data !== b.data) a.data = b.data; return; }
          if (a.dataset.mine || touched.has(a) || a.matches('script, style')) return;
          attributes(a, b);
          if (a.matches('textarea')) return;
          const wanted = new Set([...b.childNodes].map(key).filter(k => k));
          let at = a.firstChild;
          for (const want of [...b.childNodes]) {
            let have = at;
            while (have && !like(have, want)) have = have.nextSibling;
            if (!have) { a.insertBefore(document.importNode(want, true), at); continue; }
            while (at !== have) {
              const next = at.nextSibling, k = key(at);
              if (at.nodeType === 1 && (at.dataset.mine || k && wanted.has(k))) { a.insertBefore(have, at); break; }
              at.remove(); at = next;
            }
            if (at === have) at = have.nextSibling;
            update(have, want);
          }
          while (at) { const next = at.nextSibling; if (!(at.nodeType === 1 && at.dataset.mine)) at.remove(); at = next; }
        };
        // A form as the program drew it: without what a person opened in it, and without the session's own mark.
        const drawn = f => { const c = f.cloneNode(true); c.querySelectorAll('[open]').forEach(d => d.removeAttribute('open')); c.querySelectorAll('input[name=token]').forEach(i => i.setAttribute('value', '')); return c; };
        const refresh = async () => {
          const got = await fetch(address(), { cache: 'no-store' });
          if (!got.ok) return false;
          for (const f of touched) if (!f.isConnected) touched.delete(f);
          const page = new DOMParser().parseFromString(await got.text(), 'text/html');
          // This address now leads somewhere else: to the first thing that waits. Someone who is writing is not taken along.
          if (got.redirected && new URL(got.url).pathname !== here) { if (!touched.size) location.href = got.url; else say(); return true; }
          const held = document.body.dataset.hold && !page.body.dataset.hold;
          if (page.querySelector('#run')?.textContent !== document.getElementById('run')?.textContent) { location.reload(); return true; }
          const forms = [...page.querySelectorAll('form')], old = [...touched].filter(f => !forms.some(g => name(g) === name(f) && drawn(g).isEqualNode(drawn(f))));
          const focus = document.activeElement;
          document.title = page.title;
          // What someone is writing in has changed under them: that part stays as it is, and the notice says so.
          const main = document.querySelector('main');
          if (old.some(f => main.contains(f))) {
            page.querySelector('main')?.replaceWith(main.cloneNode(true));
            main.dataset.mine = '1';
            changed = 'What you are writing about has changed since you began. This part of the page was left as it was, with your words in it.';
          }
          update(document.body, page.body);
          delete main.dataset.mine;
          document.querySelectorAll('input[name=token]').forEach(i => { i.value = page.body.dataset.token; });
          if (focus && focus !== document.activeElement && focus.isConnected) focus.focus({ preventScroll: true });
          reopen(); seat(); tick(); offer();
          notify(say());
          // The questions have been rethought: on to what is first for the person, unless they are writing.
          if (held && !touched.size && document.body.dataset.first && here !== '/' + document.body.dataset.first) location.href = '/';
          return true;
        };

        document.querySelectorAll('form').forEach(recall);
        reopen(); seat(); tick(); offer();
        if (list) {
          list.scrollTop = +(store(sessionStorage, 'place') || 0);
          const cur = list.querySelector('a.cur'), box = list.getBoundingClientRect(), at = cur?.getBoundingClientRect();
          if (at && list.scrollHeight > list.clientHeight && (at.top < box.top || at.bottom > box.bottom)) list.scrollTop += at.top - box.top - box.height / 3;
        }
        notify(say());
        setInterval(tick, 1000);
        let seen = null, asking = false;
        setInterval(async () => {
          if (asking) return;
          asking = true;
          try {
            const now = await (await fetch('/version', { cache: 'no-store' })).text();
            if (seen === null) seen = document.body.dataset.version || now;
            if (now !== seen && await refresh()) seen = now;
          } catch (e) { }
          asking = false;
        }, 4000);
        // A build that serves an address of its own is said to be up when it answers.
        document.querySelectorAll('[data-opens]').forEach(async e => {
          for (let i = 0; i < 300; i++) {
            try { await fetch(e.dataset.opens, { mode: 'no-cors', cache: 'no-store' }); e.textContent = 'It is up.'; return; } catch (x) { }
            await new Promise(r => setTimeout(r, 2000));
          }
        });
        })();
        """;
}
