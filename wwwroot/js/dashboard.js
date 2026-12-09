(() => {
  'use strict';

  const dataElement = document.getElementById('dashboard-data');
  if (!dataElement) {
    return;
  }

  let dashboardData;
  try {
    dashboardData = JSON.parse(dataElement.textContent || '{}');
  } catch (error) {
    console.error('Dashboard data could not be parsed.', error);
    return;
  }

  if (typeof window.Chart === 'undefined') {
    console.error('Chart.js did not load; dashboard charts cannot be rendered.');
    return;
  }

  const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  const rootStyles = getComputedStyle(document.documentElement);
  const bodyStyles = getComputedStyle(document.body);
  const cssVar = (name, fallback) => rootStyles.getPropertyValue(name).trim() || fallback;
  const numberFormatter = new Intl.NumberFormat('en-US');

  Chart.defaults.color = cssVar('--chart-text', '#72859a');
  Chart.defaults.font.family = bodyStyles.fontFamily;
  Chart.defaults.font.size = 10;
  Chart.defaults.borderColor = cssVar('--chart-grid', '#edf2f7');

  const animation = reducedMotion
    ? false
    : {
        duration: 700,
        easing: 'easeOutQuart'
      };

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
    id: 'oeeTargetLine',
    afterDatasetsDraw(chart) {
      const { ctx, chartArea, scales } = chart;
      if (!chartArea || !scales.y) {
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
      ctx.setLineDash([]);

      const label = `Target ${target}%`;
      ctx.font = `600 9px ${Chart.defaults.font.family}`;
      const textWidth = ctx.measureText(label).width;
      const labelWidth = textWidth + 12;
      const labelHeight = 16;
      const labelX = chartArea.right - labelWidth;
      const labelY = Math.max(chartArea.top + 1, y - labelHeight - 3);

      ctx.fillStyle = '#fffbeb';
      if (typeof ctx.roundRect === 'function') {
        ctx.beginPath();
        ctx.roundRect(labelX, labelY, labelWidth, labelHeight, 4);
        ctx.fill();
      } else {
        ctx.fillRect(labelX, labelY, labelWidth, labelHeight);
      }

      ctx.fillStyle = cssVar('--amber-ink', '#b45309');
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillText(label, labelX + labelWidth / 2, labelY + labelHeight / 2 + 0.5);
      ctx.restore();
    }
  });

  const doughnutCenterPlugin = (totalLabel) => ({
    id: 'downtimeCenterLabel',
    afterDraw(chart) {
      const { ctx, chartArea } = chart;
      if (!chartArea) {
        return;
      }

      const x = (chartArea.left + chartArea.right) / 2;
      const y = (chartArea.top + chartArea.bottom) / 2;

      ctx.save();
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillStyle = cssVar('--ink', '#0f2033');
      ctx.font = `700 27px ${Chart.defaults.font.family}`;
      ctx.fillText(totalLabel, x, y - 8);
      ctx.fillStyle = cssVar('--text-faint', '#8b9aac');
      ctx.font = `600 8px ${Chart.defaults.font.family}`;
      ctx.fillText('MINUTES DOWNTIME', x, y + 14);
      ctx.restore();
    }
  });

  const renderOeeChart = () => {
    const canvas = document.getElementById('oeeChart');
    if (!canvas || !dashboardData.oee) {
      return;
    }

    const colors = [
      cssVar('--chart-cyan', '#06b6d4'),
      cssVar('--chart-blue', '#2563eb'),
      cssVar('--chart-green', '#10b981'),
      cssVar('--chart-navy', '#1e3a5f')
    ];

    new Chart(canvas, {
      type: 'bar',
      data: {
        labels: dashboardData.oee.labels,
        datasets: [{
          label: 'Percentage',
          data: dashboardData.oee.values,
          backgroundColor: colors,
          hoverBackgroundColor: colors,
          borderRadius: 7,
          borderSkipped: false,
          maxBarThickness: 46,
          barPercentage: 0.62,
          categoryPercentage: 0.72
        }]
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        animation,
        layout: {
          padding: { top: 20, right: 2, bottom: 0, left: 0 }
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
              font: { size: 9.5, weight: '600' },
              padding: 6
            }
          },
          y: {
            beginAtZero: true,
            max: 100,
            border: { display: false },
            grid: {
              color: cssVar('--chart-grid', '#edf2f7')
            },
            ticks: {
              stepSize: 25,
              color: cssVar('--chart-text', '#72859a'),
              padding: 7,
              callback: (value) => `${value}%`
            }
          }
        },
        plugins: {
          legend: { display: false },
          tooltip: {
            ...tooltipBase,
            displayColors: false,
            callbacks: {
              label: (context) => `${Number(context.parsed.y).toFixed(2)}%`
            }
          }
        }
      },
      plugins: [targetLinePlugin(dashboardData.oee.target)]
    });
  };

  const renderProductionChart = () => {
    const canvas = document.getElementById('productionChart');
    if (!canvas || !dashboardData.production) {
      return;
    }

    const blue = cssVar('--chart-blue', '#2563eb');
    const cyan = cssVar('--chart-cyan', '#06b6d4');
    const green = cssVar('--chart-green', '#10b981');

    new Chart(canvas, {
      type: 'bar',
      data: {
        labels: dashboardData.production.labels,
        datasets: [
          {
            type: 'bar',
            label: 'Total output',
            data: dashboardData.production.total,
            order: 2,
            backgroundColor: (context) => {
              const { chart } = context;
              const { ctx, chartArea } = chart;
              if (!chartArea) {
                return `${blue}4d`;
              }

              const gradient = ctx.createLinearGradient(0, chartArea.top, 0, chartArea.bottom);
              gradient.addColorStop(0, 'rgba(37, 99, 235, 0.88)');
              gradient.addColorStop(0.65, 'rgba(59, 130, 246, 0.5)');
              gradient.addColorStop(1, 'rgba(56, 189, 248, 0.22)');
              return gradient;
            },
            hoverBackgroundColor: cyan,
            borderRadius: 5,
            borderSkipped: false,
            maxBarThickness: 31,
            categoryPercentage: 0.66,
            barPercentage: 0.88
          },
          {
            type: 'line',
            label: 'Good output',
            data: dashboardData.production.good,
            order: 1,
            borderColor: green,
            backgroundColor: green,
            borderWidth: 2,
            tension: 0.36,
            pointRadius: 3,
            pointHoverRadius: 5,
            pointBackgroundColor: '#ffffff',
            pointBorderColor: green,
            pointBorderWidth: 2,
            pointHoverBackgroundColor: green,
            pointHoverBorderColor: '#ffffff',
            pointHoverBorderWidth: 2,
            fill: false
          }
        ]
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        animation,
        layout: {
          padding: { top: 3, right: 4, bottom: 0, left: 0 }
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
              font: { size: 9.5, weight: '600' },
              padding: 6
            }
          },
          y: {
            beginAtZero: true,
            border: { display: false },
            grid: {
              color: cssVar('--chart-grid', '#edf2f7')
            },
            ticks: {
              maxTicksLimit: 6,
              color: cssVar('--chart-text', '#72859a'),
              padding: 7,
              callback: (value) => numberFormatter.format(value)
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
              padding: 14,
              color: cssVar('--chart-text', '#72859a'),
              font: { size: 9.5, weight: '600' }
            }
          },
          tooltip: {
            ...tooltipBase,
            callbacks: {
              title: (items) => `Hour ${items[0].label}`,
              label: (context) => {
                const value = numberFormatter.format(context.parsed.y);
                const suffix = context.dataset.type === 'line' ? 'good units' : 'units';
                return `${context.dataset.label}: ${value} ${suffix}`;
              }
            }
          }
        }
      }
    });
  };

  const renderDowntimeChart = () => {
    const canvases = [
      document.getElementById('downtimeChart'),
      document.getElementById('downtimeBreakdownChart')
    ].filter(Boolean);
    const downtime = dashboardData.downtime;
    if (canvases.length === 0 || !downtime || !Array.isArray(downtime.minutes) || downtime.minutes.length === 0) {
      return;
    }

    const colors = downtime.keys.map((key) => {
      const cssName = `--downtime-${String(key).toLowerCase()}`;
      return cssVar(cssName, '#94a3b8');
    });

    canvases.forEach((canvas) => {
      new Chart(canvas, {
        type: 'doughnut',
        data: {
          labels: downtime.labels,
          datasets: [{
            data: downtime.minutes,
            backgroundColor: colors,
            hoverBackgroundColor: colors,
            borderColor: '#ffffff',
            borderWidth: 3,
            hoverOffset: 4,
            spacing: 1
          }]
        },
        options: {
          responsive: true,
          maintainAspectRatio: false,
          animation,
          layout: {
            padding: 4
          },
          plugins: {
            legend: { display: false },
            tooltip: {
              ...tooltipBase,
              callbacks: {
                label: (context) => {
                  const minutes = numberFormatter.format(context.parsed);
                  const share = downtime.shares?.[context.dataIndex];
                  return share === undefined
                    ? `${minutes} min`
                    : `${minutes} min · ${share}%`;
                }
              }
            }
          }
        },
        plugins: [doughnutCenterPlugin(downtime.totalLabel || numberFormatter.format(downtime.total || 0))]
      });
    });
  };

  const renderProductionLossChart = () => {
    const canvas = document.getElementById('lossChart');
    const losses = dashboardData.productionLosses;
    if (!canvas || !losses || !Array.isArray(losses.minutes) || losses.minutes.length === 0) {
      if (canvas) {
        canvas.parentElement.style.display = 'none';
      }
      return;
    }

    const categoryColors = [
      cssVar('--chart-cyan', '#06b6d4'),    // Availability
      cssVar('--chart-blue', '#2563eb'),    // Performance
      cssVar('--chart-green', '#10b981')    // Quality
    ];

    new Chart(canvas, {
      type: 'bar',
      data: {
        labels: losses.labels,
        datasets: [{
          label: 'Loss (minutes)',
          data: losses.minutes,
          backgroundColor: (context) => {
            const index = context.dataIndex;
            return categoryColors[index % categoryColors.length];
          },
          hoverBackgroundColor: (context) => {
            const index = context.dataIndex;
            return categoryColors[index % categoryColors.length];
          },
          borderRadius: 5,
          borderSkipped: false,
          maxBarThickness: 30,
          categoryPercentage: 0.6,
          barPercentage: 0.8
        }]
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        animation,
        layout: {
          padding: { top: 20, right: 2, bottom: 0, left: 0 }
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
              font: { size: 9.5, weight: '600' },
              padding: 6
            }
          },
          y: {
            beginAtZero: true,
            max: Math.max(...losses.minutes) * 1.15,
            border: { display: false },
            grid: {
              color: cssVar('--chart-grid', '#edf2f7')
            },
            ticks: {
              stepSize: Math.max(10, Math.floor(Math.max(...losses.minutes) / 5)),
              color: cssVar('--chart-text', '#72859a'),
              padding: 7,
              callback: (value) => `${value} min`
            }
          }
        },
        plugins: {
          legend: { display: false },
          tooltip: {
            ...tooltipBase,
            displayColors: false,
            callbacks: {
              label: (context) => {
                const minutes = numberFormatter.format(context.parsed.y);
                const share = losses.percent?.[context.dataIndex];
                return `${minutes} min · ${share === undefined ? '' : share}% of planned`;
              }
            }
          }
        }
      }
    });
  };

  const machineTargetLinePlugin = (target) => ({
    id: 'machineTargetLine',
    afterDatasetsDraw(chart) {
      const { ctx, chartArea, scales } = chart;
      if (!chartArea || !scales.x || !Number.isFinite(target)) {
        return;
      }

      const x = scales.x.getPixelForValue(target);
      if (!Number.isFinite(x) || x < chartArea.left || x > chartArea.right) {
        return;
      }

      ctx.save();
      ctx.beginPath();
      ctx.setLineDash([4, 4]);
      ctx.lineWidth = 1;
      ctx.strokeStyle = cssVar('--chart-amber', '#f59e0b');
      ctx.moveTo(x, chartArea.top);
      ctx.lineTo(x, chartArea.bottom);
      ctx.stroke();
      ctx.setLineDash([]);

      const label = `Target ${target}%`;
      ctx.font = '600 9px system-ui, sans-serif';
      ctx.fillStyle = cssVar('--chart-amber', '#f59e0b');
      const labelX = Math.min(x + 4, chartArea.right - 62);
      ctx.fillText(label, labelX, chartArea.top + 9);
      ctx.restore();
    }
  });

  const renderMachineComparisonChart = () => {
    const canvas = document.getElementById('machineComparisonChart');
    const machines = dashboardData.machines;
    if (!canvas || !machines || !Array.isArray(machines.labels) || machines.labels.length === 0) {
      return;
    }

    const ratingColors = {
      good: cssVar('--chart-green', '#10b981'),
      warning: cssVar('--chart-amber', '#f59e0b'),
      critical: '#ef4444',
      info: cssVar('--chart-cyan', '#06b6d4')
    };
    const colors = (machines.ratings || []).map((rating) => ratingColors[rating] || cssVar('--chart-blue', '#2563eb'));

    new Chart(canvas, {
      type: 'bar',
      data: {
        labels: machines.labels,
        datasets: [{
          label: 'OEE',
          data: machines.values,
          backgroundColor: colors,
          hoverBackgroundColor: colors,
          borderRadius: 4,
          borderSkipped: false,
          maxBarThickness: 19,
          categoryPercentage: 0.72,
          barPercentage: 0.9
        }]
      },
      options: {
        indexAxis: 'y',
        responsive: true,
        maintainAspectRatio: false,
        animation,
        layout: {
          padding: { top: 15, right: 18, bottom: 0, left: 0 }
        },
        interaction: {
          mode: 'index',
          intersect: false
        },
        scales: {
          x: {
            beginAtZero: true,
            max: 100,
            border: { display: false },
            grid: {
              color: cssVar('--chart-grid', '#edf2f7')
            },
            ticks: {
              stepSize: 25,
              color: cssVar('--chart-text', '#72859a'),
              padding: 7,
              callback: (value) => `${value}%`
            }
          },
          y: {
            border: { display: false },
            grid: { display: false },
            ticks: {
              color: cssVar('--chart-text', '#72859a'),
              font: { size: 9.5, weight: '600' },
              padding: 6
            }
          }
        },
        plugins: {
          legend: { display: false },
          tooltip: {
            ...tooltipBase,
            displayColors: false,
            callbacks: {
              title: (items) => items[0]?.label || 'Machine',
              label: (context) => `OEE: ${Number(context.parsed.x).toFixed(2)}%`
            }
          }
        }
      },
      plugins: [machineTargetLinePlugin(machines.target)]
    });
  };

  const renderOeeTrendChart = () => {
    const canvas = document.getElementById('oeeTrendChart');
    const trend = dashboardData.trend;
    if (!canvas || !trend || !Array.isArray(trend.labels) || trend.labels.length < 2) {
      return;
    }

    const series = [
      { label: 'OEE', data: trend.oee, color: cssVar('--chart-navy', '#1e3a5f'), width: 2.4, radius: 3 },
      { label: 'Availability', data: trend.availability, color: cssVar('--chart-cyan', '#06b6d4'), width: 1.5, radius: 2 },
      { label: 'Performance', data: trend.performance, color: cssVar('--chart-blue', '#2563eb'), width: 1.5, radius: 2 },
      { label: 'Quality', data: trend.quality, color: cssVar('--chart-green', '#10b981'), width: 1.5, radius: 2 }
    ];

    new Chart(canvas, {
      type: 'line',
      data: {
        labels: trend.labels,
        datasets: series.map((item) => ({
          label: item.label,
          data: item.data,
          borderColor: item.color,
          backgroundColor: item.color,
          borderWidth: item.width,
          tension: 0.32,
          pointRadius: item.radius,
          pointHoverRadius: item.radius + 2,
          pointBackgroundColor: '#ffffff',
          pointBorderColor: item.color,
          pointBorderWidth: 1.8,
          pointHoverBackgroundColor: item.color,
          pointHoverBorderColor: '#ffffff',
          fill: false
        }))
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        animation,
        layout: {
          padding: { top: 20, right: 4, bottom: 0, left: 0 }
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
              font: { size: 9.5, weight: '600' },
              padding: 6
            }
          },
          y: {
            beginAtZero: true,
            max: 100,
            border: { display: false },
            grid: {
              color: cssVar('--chart-grid', '#edf2f7')
            },
            ticks: {
              stepSize: 25,
              color: cssVar('--chart-text', '#72859a'),
              padding: 7,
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
              padding: 13,
              color: cssVar('--chart-text', '#72859a'),
              font: { size: 9.5, weight: '600' }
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
      plugins: [targetLinePlugin(trend.target)]
    });
  };

  try {
    renderOeeChart();
    renderProductionChart();
    renderDowntimeChart();
    renderProductionLossChart();
    renderOeeTrendChart();
    renderMachineComparisonChart();
  } catch (error) {
    console.error('Dashboard chart initialization failed.', error);
  }

  const refreshButtons = document.querySelectorAll('[data-dashboard-refresh]');
  refreshButtons.forEach((button) => {
    button.addEventListener('click', () => {
      if (button.classList.contains('is-refreshing')) {
        return;
      }

      button.classList.add('is-refreshing');
      button.setAttribute('aria-busy', 'true');
      button.setAttribute('disabled', 'disabled');

      const label = button.querySelector('[data-refresh-label]');
      if (label) {
        label.textContent = 'Refreshing';
      }

      window.setTimeout(() => {
        window.location.reload();
      }, 260);
    });
  });

})();