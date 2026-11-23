const maps = {};

export function initMap(elementId, lat, lng, zoom) {
    const map = L.map(elementId).setView([lat, lng], zoom);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
        maxZoom: 19,
        attribution: '&copy; OpenStreetMap contributors'
    }).addTo(map);
    maps[elementId] = map;
}

export function addMarker(elementId, lat, lng, popupText) {
    const marker = L.marker([lat, lng]).addTo(maps[elementId]);
    if (popupText) marker.bindPopup(popupText);
}

export function disposeMap(elementId) {
    maps[elementId]?.remove();
    delete maps[elementId];
}