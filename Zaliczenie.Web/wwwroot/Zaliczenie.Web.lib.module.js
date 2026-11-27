// Blazor JS initializer (loaded automatically by blazor.web.js).
// Sets <body data-blazor-ready="true"> once the page is usable, so E2E tests know when to interact:
// - interactive pages: the <InteractiveReady /> component calls markBlazorReady after its first
//   interactive render (event handlers are attached by then),
// - purely static pages (e.g. access denied): right after Blazor itself has started.

window.markBlazorReady = () => document.body.setAttribute('data-blazor-ready', 'true');

function hasInteractiveServerComponents() {
    const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_COMMENT);
    while (walker.nextNode()) {
        if (walker.currentNode.nodeValue.includes('Blazor:{"type":"server"')) {
            return true;
        }
    }
    return false;
}

export function beforeWebStart() {
    // captured before Blazor consumes the prerendered component markers
    window.__hasInteractiveServer = hasInteractiveServerComponents();
}

export function afterWebStarted() {
    if (!window.__hasInteractiveServer) {
        window.markBlazorReady();
    }
}
