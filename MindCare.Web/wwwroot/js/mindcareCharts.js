window.mindcareCharts = {
    instances: {},

    renderLineChart: function (canvasId, labels, values, label) {
        const canvas = document.getElementById(canvasId);
        if (!canvas || typeof Chart === 'undefined') return;

        if (this.instances[canvasId]) {
            this.instances[canvasId].destroy();
        }

        this.instances[canvasId] = new Chart(canvas, {
            type: 'line',
            data: {
                labels: labels,
                datasets: [{
                    label: label,
                    data: values,
                    borderColor: '#0f766e',
                    backgroundColor: 'rgba(15, 118, 110, 0.12)',
                    fill: true,
                    tension: 0.25,
                    pointRadius: 5
                }]
            },
            options: {
                responsive: true,
                plugins: { legend: { display: true } },
                scales: { y: { beginAtZero: true } }
            }
        });
    },

    renderGroupedBarChart: function (canvasId, labels, datasets) {
        const canvas = document.getElementById(canvasId);
        if (!canvas || typeof Chart === 'undefined') return;

        if (this.instances[canvasId]) {
            this.instances[canvasId].destroy();
        }

        const palette = ['#0f766e', '#2563eb', '#d97706'];
        const formatted = datasets.map((ds, idx) => ({
            label: ds.label,
            data: ds.data,
            backgroundColor: palette[idx % palette.length],
            borderRadius: 6
        }));

        this.instances[canvasId] = new Chart(canvas, {
            type: 'bar',
            data: { labels: labels, datasets: formatted },
            options: {
                responsive: true,
                scales: { y: { beginAtZero: true } }
            }
        });
    }
};
