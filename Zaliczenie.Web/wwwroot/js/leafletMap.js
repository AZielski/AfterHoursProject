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
}

function textPopup(text) {
    const div = document.createElement('div');
    div.style.whiteSpace = 'pre-line';
    div.textContent = text ?? '';
    return div;
}