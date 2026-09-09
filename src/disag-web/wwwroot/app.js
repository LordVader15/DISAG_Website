const lanesElement = document.getElementById('lanes');
const rawStateElement = document.getElementById('rawState');
const connectionStateElement = document.getElementById('connectionState');
const connectionDotElement = document.getElementById('connectionDot');
const refreshButton = document.getElementById('refreshButton');

const laneMap = new Map();

function setConnection(isLive, label) {
  connectionStateElement.textContent = label;
  connectionDotElement.classList.toggle('live', isLive);
}

function laneCardTemplate(state) {
  if (!state) {
    return `<article class="lane" data-range="undefined"><h3 class="lane-title">Lane undefined</h3></article>`;
  }
  const latest = state.latestShot;
  const name = latest?.shooter
    ? [latest.shooter.firstname, latest.shooter.lastname].filter(Boolean).join(' ')
    : 'Unknown shooter';
  const club = latest?.shooter?.club?.shortName || latest?.shooter?.club?.name || 'No club';
  const value = latest ? `${latest.fullValue} / ${latest.decValue.toFixed(1)}` : 'No shot yet';
  const position = latest ? `X ${latest.x}  Y ${latest.y}` : 'Waiting for first shot';
  const time = latest ? new Date(latest.shotDateTime).toLocaleTimeString() : '--:--:--';

  const TARGET_MIN_X = -1500;
  const TARGET_MAX_X = 1500;
  const TARGET_MIN_Y = -1500;
  const TARGET_MAX_Y = 1500;

  function clamp(v, min, max) { return Math.max(min, Math.min(max, v)); }
  function mapToPct(v, min, max) {
    const clamped = clamp(v, min, max);
    return ((clamped - min) / (max - min)) * 100;
  }

  const shotsHtml = state.shots && state.shots.length > 0
    ? state.shots.map((shot, idx) => {
        const leftPct = mapToPct(shot.x, TARGET_MIN_X, TARGET_MAX_X);
        const topPct = 100 - mapToPct(shot.y, TARGET_MIN_Y, TARGET_MAX_Y);
        return `
          <div class="shot-marker" style="left: ${leftPct}%; top: ${topPct}%;" title="${shot.fullValue}/${shot.decValue.toFixed(1)}">
            <span class="shot-value">${shot.fullValue}</span>
          </div>
        `;
      }).join('')
    : '';

  return `
    <article class="lane" data-range="${state.range}">
      <div class="lane-top">
        <h3 class="lane-title">Lane ${state.range}</h3>
        <div class="lane-count">#${state.shotCount}</div>
      </div>
      <div class="target-container">
        <img src="/pictures/air_rifle_target.png" alt="Target" class="target-image" />
        <div class="target-overlay">
          ${shotsHtml}
        </div>
      </div>
      <div class="metric">
        <span>Latest result</span>
        <strong>${value}</strong>
      </div>
      <div class="metric">
        <span>Shooter</span>
        <strong>${name}</strong>
      </div>
      <div class="metric">
        <span>Club</span>
        <strong>${club}</strong>
      </div>
      <div class="metric">
        <span>Shot position</span>
        <strong>${position}</strong>
      </div>
      <div class="badge">Updated ${time}</div>
    </article>
  `;
}

function renderLanes(states) {
  const sorted = [...states].sort((a, b) => a.range - b.range);

  laneMap.clear();
  lanesElement.innerHTML = sorted.map((state) => {
    laneMap.set(state.range, state);
    return laneCardTemplate(state);
  }).join('');

  rawStateElement.textContent = JSON.stringify(sorted, null, 2);
}

function upsertLane(state) {
  laneMap.set(state.range, state);
  renderLanes([...laneMap.values()]);
}

async function loadState() {
  const response = await fetch('/api/state');
  if (!response.ok) {
    throw new Error(`State request failed: ${response.status}`);
  }

  const states = await response.json();
  renderLanes(states);
}

async function connect() {
  try {
    const response = await fetch('/api/state');
    const states = await response.json();
    renderLanes(states);
    setConnection(true, 'Live');
  } catch (error) {
    setConnection(false, 'Disconnected');
  }

  const source = new EventSource('/api/live');

  source.addEventListener('message', (event) => {
    try {
      const data = JSON.parse(event.data);
      renderLanes(data);
    } catch(e){}
  });

  source.addEventListener('snapshot', (event) => {
    renderLanes(JSON.parse(event.data));
    setConnection(true, 'Live');
  });

  source.addEventListener('lane', (event) => {
    upsertLane(JSON.parse(event.data));
    setConnection(true, 'Live');
  });

  source.onopen = () => setConnection(true, 'Live');
  source.onerror = () => setConnection(false, 'Reconnecting...');
}

refreshButton.addEventListener('click', loadState);

connect();
