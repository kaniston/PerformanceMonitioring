(() => {
  'use strict';

  const dataElement = document.getElementById('analytics-data');
  if (!dataElement) {
    return;
  }

  let analyticsData;
  try {
    analyticsData = JSON.parse(dataElement.textContent || '{}');
  } catch (error) {
    console.error('Analytics data could not be parsed.', error);
    return;
  }

  if (typeof window.Chart === 'undefined') {
    console.error('Chart.js did not load; analytics charts cannot be rendered.');
    return;
  }

  const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  const animation = reducedMotion ? false : { duration: 520, easing: 'easeOutQuart' };
  const rootStyles = getComputedStyle(document.documentElement);
  const bodyStyles = getComputedStyle(document.body);
  const cssVar = (name, fallback) => rootStyles.getPropertyValue(name).trim() || fallback;

  Chart.defaults.color = cssVar('--chart-text', '#72859a');
  Chart.defaults.font.family = bodyStyles.fontFamily;
  Chart.defaults.font.size = 10;
  Chart.defaults.borderColor = cssVar('--chart-grid', '#edf2f7');

  const tooltipBase = {
    backgroundColor: '#0b1b31',
    titleColor: '#f8fafc',
    bodyColor: '#dbe8f5',
    borderColor: 'rgba(148, 163, 184, 0.16)',
    borderWidth: 1,
    padding: 10,
    cornerRadius: 8,
    titleFont: { size: 10, weight: '600' },
    bodyFont: { size: 10 },
    displayColors: true,
    boxPadding: 4
  };

  const targetLinePlugin = (target) => ({
    id: 'analyticsTargetLine',
    afterDatasetsDraw(chart) {
      const { ctx, chartArea, scales } = chart;
      if (!chartArea || !scales.y || !Number.isFinite(target)) {
        return;
      }

      const y = scales.y.getPixelForValue(target);
      if (!Number.isFinite(y) || y < chartArea.top || y > chartArea.bottom) {
        return;
      }

      ctx.save();
      ctx.beginPath();
      ctx.setLineDash([4, 4]);
      ctx.lineWidth = 1;
      ctx.strokeStyle = cssVar('--chart-amber', '#f59e0b');
      ctx.moveTo(chartArea.left, y);
      ctx.lineTo(chartArea.right, y);
      ctx.stroke();
      ctx.restore();
    }
  });

  const createTrendChart = (canvasId, series) => {
    const canvas = document.getElementById(canvasId);
    if (!canvas || !series || !Array.isArray(series.labels) || series.labels.length === 0) {
      return;
    }

    const definitions = [
      { label: 'OEE', data: series.oee, color: cssVar('--chart-navy', '#1e3a5f'), width: 2.4 },
      { label: 'Availability', data: series.availability, color: cssVar('--chart-cyan', '#06b6d4'), width: 1.6 },
      { label: 'Performance', data: series.performance, color: cssVar('--chart-blue', '#2563eb'), width: 1.6 },
      { label: 'Quality', data: series.quality, color: cssVar('--chart-green', '#10b981'), width: 1.6 }
    ];

    new Chart(canvas, {
      type: 'line',
      data: {
        labels: series.labels,
        datasets: definitions.map((definition) => ({
          label: definition.label,
          data: definition.data,
          borderColor: definition.color,
          backgroundColor: definition.color,
          borderWidth: definition.width,
          tension: 0.32,
          pointRadius: 2.4,
          pointHoverRadius: 4,
          pointBackgroundColor: '#ffffff',
          pointBorderColor: definition.color,
          pointBorderWidth: 1.8,
          pointHoverBackgroundColor: definition.color,
          pointHoverBorderColor: '#ffffff',
          fill: false
        }))
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        animation,
        layout: {
          padding: { top: 10, right: 5, bottom: 0, left: 0 }
        },
        interaction: {
          mode: 'index',
          intersect: false
        },
        scales: {
          x: {
            border: { display: false },
            grid: { display: false },
            ticks: {
              color: cssVar('--chart-text', '#72859a'),
              font: { size: 9, weight: '600' },
              maxRotation: 0,
              autoSkip: true,
              maxTicksLimit: 8
            }
          },
          y: {
            beginAtZero: true,
            max: 100,
            border: { display: false },
            grid: { color: cssVar('--chart-grid', '#edf2f7') },
            ticks: {
              stepSize: 25,
              color: cssVar('--chart-text', '#72859a'),
              callback: (value) => `${value}%`
            }
          }
        },
        plugins: {
          legend: {
            position: 'top',
            align: 'end',
            labels: {
              usePointStyle: true,
              pointStyle: 'circle',
              boxWidth: 6,
              boxHeight: 6,
              padding: 12,
              color: cssVar('--chart-text', '#72859a'),
              font: { size: 9, weight: '600' }
            }
          },
          tooltip: {
            ...tooltipBase,
            callbacks: {
              label: (context) => `${context.dataset.label}: ${Number(context.parsed.y).toFixed(2)}%`
            }
          }
        }
      },
      plugins: [targetLinePlugin(analyticsData.target)]
    });
  };

  try {
    createTrendChart('trendDailyChart', analyticsData.daily);
    createTrendChart('trendWeeklyChart', analyticsData.weekly);
    createTrendChart('trendMonthlyChart', analyticsData.monthly);
  } catch (error) {
    console.error('Analytics chart initialization failed.', error);
  }
})();
