const maps = {};
const reportMarkers = {};

export function initMap(elementId, lat, lng, zoom) {
    const map = L.map(elementId).setView([lat, lng], zoom);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
        maxZoom: 19,
        attribution: '&copy; OpenStreetMap contributors'
    }).addTo(map);
    maps[elementId] = map;
    reportMarkers[elementId] = new Map();
}

export function addMarker(elementId, lat, lng, popupText) {
    const marker = L.marker([lat, lng]).addTo(maps[elementId]);

    if (popupText) {
        marker.bindPopup(textPopup(popupText));
    }
}

export function upsertReportMarker(elementId, report, dotNetRef) {
    const map = maps[elementId];

    if (!map) {
        return;
    }

    const markers = reportMarkers[elementId];
    const existing = markers.get(report.id);

    if (existing) {
        existing.setLatLng([report.lat, report.lng]);
        existing.setStyle({ color: report.color, fillColor: report.color });
        existing.setRadius(report.radius ?? 9);
        existing.setPopupContent(textPopup(report.popup));
        return;
    }

    const marker = L.circleMarker([report.lat, report.lng], {
        radius: report.radius ?? 9,
        weight: 2, color: report.color, fillColor: report.color, fillOpacity: 0.8
    })
        .bindPopup(textPopup(report.popup))
        .addTo(map);

    marker.on('click', () => dotNetRef?.invokeMethodAsync('OnMarkerClicked', report.id));
    markers.set(report.id, marker);
}

export function highlightMarker(elementId, id) {
    const map = maps[elementId];
    const marker = reportMarkers[elementId]?.get(id);

    if (!map || !marker) {
        return;
    }

    map.setView(marker.getLatLng(), Math.max(map.getZoom(), 15));
    marker.openPopup();
}

export function fitToMarkers(elementId) {
    const map = maps[elementId];
    const markers = [...(reportMarkers[elementId]?.values() ?? [])];

    if (map && markers.length > 0) {
        map.fitBounds(L.featureGroup(markers).getBounds().pad(0.2), { maxZoom: 15 });
    }
}

export function disposeMap(elementId) {
    maps[elementId]?.remove();
    delete maps[elementId];
    delete reportMarkers[elementId];
    delete trackLayers[elementId];
}

const trackLayers = {};

export function addStation(elementId, s) {
    const map = maps[elementId];
    if (!map) return;
    L.circle([s.lat, s.lng], { radius: s.rangeM, color: '#2563EB', weight: 1, dashArray: '4 6', fill: false }).addTo(map);
    L.circleMarker([s.lat, s.lng], { radius: 7, color: '#1E3A8A', fillColor: s.color, fillOpacity: 1, weight: 2 })
        .bindPopup(textPopup(s.popup))
        .addTo(map);
}

export function upsertTrack(elementId, t, dotNetRef) {
    const map = maps[elementId];
    if (!map || t.path.length === 0) return;

    trackLayers[elementId] ??= new Map();
    const style = { color: t.color, weight: 3, opacity: t.active ? 0.9 : 0.35, dashArray: t.active ? null : '6 6' };
    const icon = arrowIcon(t.heading ?? 0, t.color, t.active);
    const head = t.path[t.path.length - 1];
    const entry = trackLayers[elementId].get(t.id);

    if (!entry) {
        const line = L.polyline(t.path, style).addTo(map);
        const marker = L.marker(head, { icon }).bindPopup(textPopup(t.popup)).addTo(map);
        const click = () => dotNetRef?.invokeMethodAsync('OnTrackClicked', t.id);
        line.on('click', click);
        marker.on('click', click);
        trackLayers[elementId].set(t.id, { line, head: marker });
    } else {
        entry.line.setLatLngs(t.path);
        entry.line.setStyle(style);
        entry.head.setLatLng(head);
        entry.head.setIcon(icon);
        entry.head.setPopupContent(textPopup(t.popup));
    }
}

export function focusTrack(elementId, id) {
    const map = maps[elementId];
    const entry = trackLayers[elementId]?.get(id);
    if (!map || !entry) return;
    map.fitBounds(entry.line.getBounds().pad(0.3), { maxZoom: 16 });
    entry.head.openPopup();
}

function arrowIcon(heading, color, active) {
    const div = document.createElement('div');
    div.textContent = '➤';
    div.style.cssText = `transform: rotate(${heading - 90}deg); color: ${color}; font-size: 22px;
                         line-height: 24px; text-align: center; opacity: ${active ? 1 : 0.5};`;
    return L.divIcon({ html: div, className: '', iconSize: [24, 24], iconAnchor: [12, 12] });
}

function textPopup(text) {
    const div = document.createElement('div');
    div.style.whiteSpace = 'pre-line';
    div.textContent = text ?? '';
    return div;
}