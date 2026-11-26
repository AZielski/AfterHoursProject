const charts = new WeakMap();

function applyDefaults() {
    const d = Chart.defaults;
    d.font.family = getComputedStyle(document.body).fontFamily;
    d.color = '#6c757d';
    d.borderColor = 'rgba(0,0,0,0.06)';
    d.plugins.legend.position = 'bottom';
    d.plugins.legend.labels.usePointStyle = true;
    d.plugins.tooltip.mode = 'index';
    d.plugins.tooltip.intersect = false;
    d.elements.bar.borderRadius = 4;
    d.elements.line.borderWidth = 2;
    d.elements.point.radius = 0;
    d.elements.point.hoverRadius = 5;
    d.maintainAspectRatio = false;
}

export function createChart(canvas, config) {
    if (!window.Chart) throw new Error('Chart.js nie jest załadowany');
    applyDefaults();
    const chart = new Chart(canvas, config);
    charts.set(canvas, chart);
}

export function updateChart(canvas, data) {
    const chart = charts.get(canvas);
    if (!chart) return;
    chart.data.labels = data.labels;
    data.datasets.forEach((ds, i) => {
        if (chart.data.datasets[i]) Object.assign(chart.data.datasets[i], ds);
        else chart.data.datasets.push(ds);
    });
    chart.data.datasets.length = data.datasets.length;
    chart.update();
}

export function destroyChart(canvas) {
    charts.get(canvas)?.destroy();
    charts.delete(canvas);
}