// Net.Code.Csv playground: the few things Blazor cannot do on its own. Shows the drop zone while files are dragged
// over the page, resizes columns, scrolls the sheet to a row, downloads text, keeps the address in step and switches
// the theme like the documentation site does. File content never leaves the browser: it is read by Blazor's
// InputFile and handed to .NET in the same page.
window.playground = (() => {
  let depth = 0;
  const hasFiles = e => e.dataTransfer && Array.from(e.dataTransfer.types || []).includes("Files");
  const dragging = on => document.body.classList.toggle("dragging", on);

  window.addEventListener("dragenter", e => { if (hasFiles(e)) { depth++; dragging(true); } });
  window.addEventListener("dragleave", e => { if (hasFiles(e) && --depth <= 0) { depth = 0; dragging(false); } });
  window.addEventListener("drop", () => { depth = 0; dragging(false); });
  // A file dropped outside the drop zone must not replace the page.
  window.addEventListener("dragover", e => { if (hasFiles(e) && !e.target.closest(".drop-zone")) e.preventDefault(); });
  window.addEventListener("drop", e => { if (hasFiles(e) && !e.target.closest(".drop-zone")) e.preventDefault(); });

  function startResize(sheet, handle, event, owner) {
    const column = Number(handle.dataset.column);
    const cell = handle.parentElement;
    const startX = event.clientX;
    const startWidth = cell.getBoundingClientRect().width;
    const widths = getComputedStyle(sheet).getPropertyValue("--cols").trim().split(/\s+/);
    let width = startWidth;
    handle.setPointerCapture(event.pointerId);
    const move = e => {
      width = Math.max(48, Math.round(startWidth + e.clientX - startX));
      widths[column + 1] = width + "px";
      sheet.style.setProperty("--cols", widths.join(" "));
    };
    const up = () => {
      handle.removeEventListener("pointermove", move);
      handle.removeEventListener("pointerup", up);
      owner.invokeMethodAsync("ColumnResized", column, width);
    };
    handle.addEventListener("pointermove", move);
    handle.addEventListener("pointerup", up);
    event.preventDefault();
    event.stopPropagation();
  }

  return {
    init(owner) {
      document.addEventListener("pointerdown", e => {
        const handle = e.target.closest(".resize");
        const sheet = handle && handle.closest(".sheet");
        if (sheet) startResize(sheet, handle, e, owner);
      });
    },
    scrollToRow(index, rowHeight) {
      const sheet = document.querySelector(".sheet");
      if (!sheet) return;
      sheet.scrollTop = Math.max(0, index * rowHeight - sheet.clientHeight / 3);
    },
    scrollToTop() {
      const sheet = document.querySelector(".sheet");
      if (sheet) sheet.scrollTop = 0;
    },
    download(name, text, type) {
      const url = URL.createObjectURL(new Blob([text], { type: type || "text/plain" }));
      const a = Object.assign(document.createElement("a"), { href: url, download: name });
      document.body.append(a);
      a.click();
      a.remove();
      setTimeout(URL.revokeObjectURL, 1000, url);
    },
    setQuery(query) {
      history.replaceState(null, "", location.pathname + query);
    },
    copy(text) {
      return navigator.clipboard.writeText(text);
    },
    toggleTheme() {
      const next = document.documentElement.dataset.theme === "light" ? "dark" : "light";
      document.documentElement.dataset.theme = next;
      localStorage.setItem("theme", next);
    },
  };
})();
