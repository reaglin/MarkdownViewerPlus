// The page's own script: draws formulas and diagrams, and tells the window about links, dropped files and scrolling.
// A script in a document never runs (ViewPage.ContentPolicy).
(() => {
  const send = message => window.chrome.webview.postMessage(message);
  const main = document.body.querySelector('main');

  function problem(element, what, error, short) {
    const note = document.createElement(short ? 'span' : 'div');
    note.className = 'drawing-problem';
    const detail = String(error?.message ?? error).split('\n')[0].replace('KaTeX parse error: ', '');
    note.textContent = short ? `mistake in this ${what}` : `This ${what} has a mistake in it, so its text is shown. ${detail}`;
    if (short) note.title = detail;
    element.after(note);
  }

  const formulas = [];   // the drawn ones, null where there is a mistake
  const diagrams = [];   // the diagrams' sources

  function drawFormulas() {
    for (const element of main.querySelectorAll('.math')) {
      const text = element.textContent.trim();
      const block = text.startsWith('\\[');
      const source = text.slice(2, -2).trim();
      try {
        element.innerHTML = katex.renderToString(source, { output: 'mathml', displayMode: block });
        formulas.push(element.innerHTML);
      } catch (error) {
        formulas.push(null);
        element.textContent = block ? `$$${source}$$` : `$${source}$`;
        problem(element, 'formula', error, !block);
      }
    }
  }

  async function drawDiagrams() {
    const dark = matchMedia('(prefers-color-scheme: dark)').matches;
    mermaid.initialize({ startOnLoad: false, securityLevel: 'strict', suppressErrorRendering: true, theme: dark ? 'dark' : 'default' });
    let number = 0;
    for (const code of main.querySelectorAll('code.language-mermaid')) {
      const source = code.textContent;
      diagrams.push(source);
      const pre = code.parentElement;
      try {
        const { svg } = await mermaid.render(`mdv-diagram-${++number}`, source);
        const figure = document.createElement('figure');
        figure.dataset.mermaid = source;
        figure.innerHTML = svg;
        pre.replaceWith(figure);
      } catch (error) {
        problem(pre, 'diagram', error);
      }
    }
  }

  // For a saved page: the diagrams again, in light colors, whatever the window's colors are.
  async function drawForSaving() {
    const drawn = [];
    if (window.mermaid) mermaid.initialize({ startOnLoad: false, securityLevel: 'strict', suppressErrorRendering: true, theme: 'default' });
    for (const [index, source] of diagrams.entries()) {
      try { drawn.push((await mermaid.render(`mdv-saved-${index + 1}`, source)).svg); } catch { drawn.push(null); }
    }
    send({ drawn: { formulas, diagrams: drawn } });
  }

  document.addEventListener('click', event => {
    const link = event.target.closest?.('a');
    if (!link) return;
    event.preventDefault();
    const href = link.getAttribute('href');
    if (href) send({ link: href, top: scrollY });
  });
  document.addEventListener('auxclick', event => { if (event.target.closest?.('a')) event.preventDefault(); });

  document.addEventListener('dragover', event => event.preventDefault());
  document.addEventListener('drop', event => {
    event.preventDefault();
    if (event.dataTransfer.files.length) window.chrome.webview.postMessageWithAdditionalObjects({ drop: true }, event.dataTransfer.files);
  });

  let waiting = false;
  document.addEventListener('scroll', () => {
    if (waiting) return;
    waiting = true;
    setTimeout(() => { waiting = false; send({ top: scrollY }); }, 100);
  });

  window.chrome.webview.addEventListener('message', event => {
    if (event.data.place !== undefined) {
      const place = event.data.place;
      const target = document.getElementById(place) ?? document.getElementById(place.toLowerCase());
      if (target) target.scrollIntoView(); else if (place === '' || place === 'top') scrollTo(0, 0);
      send({ found: !!target || place === '' || place === 'top', place });
    } else if (event.data.draw) drawForSaving();
    else if (event.data.top !== undefined) scrollTo(0, event.data.top);
  });

  (async () => {
    if (window.katex) drawFormulas();
    if (window.mermaid) await drawDiagrams();
    send({ ready: true });
  })();
})();
