const lanesElement = document.getElementById('lanes');
const rawStateElement = document.getElementById('rawState');
const connectionStateElement = document.getElementById('connectionState');
const connectionDotElement = document.getElementById('connectionDot');
const refreshButton = document.getElementById('refreshButton');
const targetSelect = document.getElementById('targetSelect');
const targetNameInput = document.getElementById('targetNameInput');
const targetWidthInput = document.getElementById('targetWidthInput');
const targetHeightInput = document.getElementById('targetHeightInput');
const targetJsonInput = document.getElementById('targetJsonInput');
const targetEditorStatus = document.getElementById('targetEditorStatus');
const randomCountInput = document.getElementById('randomCountInput');
const randomSeedInput = document.getElementById('randomSeedInput');
const targetPreviewElement = document.getElementById('targetPreview');
const ticTacToeStatusElement = document.getElementById('ticTacToeStatus');

const laneMap = new Map();
let activeCustomTarget = null;
let savedTargets = [];

// DISAG reports X/Y in 1/100 mm. Standard paper is 200 mm square.
const TARGET_SIZE_UNITS = 20000;
const TARGET_MIN_UNIT = -(TARGET_SIZE_UNITS / 2);
const TARGET_MAX_UNIT = TARGET_SIZE_UNITS / 2;
const AIR_PISTOL_DISC_TYPES = new Set(['LP', 'LPA', 'LPS', 'LPI']);
const DISC_TYPE_NAMES = ['LG', 'LGA', 'LP', 'LPA', 'KK', 'KKA', 'KYFFH', 'ZS', 'ZSA', 'ZSTRD', 'LPS', 'LPI'];
const BULLET_DIAMETER_PERCENT = (4.5 / 200) * 100;
const AIR_RIFLE_RING_DIAMETERS_MM = [0.5, 5.5, 10.5, 15.5, 20.5, 25.5, 30.5, 35.5, 40.5, 45.5];
const AIR_PISTOL_RING_DIAMETERS_MM = [11.5, 27.5, 43.5, 59.5, 75.5, 91.5, 107.5, 123.5, 139.5, 155.5];

function escapeHtml(value) {
  return String(value ?? '')
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;')
    .replaceAll("'", '&#039;');
}

function getTargetSpecification(shot) {
  const rawDiscType = shot.DiscType ?? shot.discType;
  const discType = typeof rawDiscType === 'number'
    ? DISC_TYPE_NAMES[rawDiscType]
    : rawDiscType?.toUpperCase();
  if (AIR_PISTOL_DISC_TYPES.has(discType)) {
    return {
      name: 'air pistol',
      widthMm: 200,
      heightMm: 200,
      bullDiameterMm: 59.5,
      ringDiametersMm: AIR_PISTOL_RING_DIAMETERS_MM
    };
  }

  return {
    name: 'air rifle',
    widthMm: 200,
    heightMm: 200,
    bullDiameterMm: 30.5,
    ringDiametersMm: AIR_RIFLE_RING_DIAMETERS_MM
  };
}

function clamp(value, min, max) {
  return Math.max(min, Math.min(max, value));
}

function mapCoordinateToPercent(value, sizeMm = 200) {
  const minUnit = -(sizeMm * 100 / 2);
  const maxUnit = sizeMm * 100 / 2;
  const clamped = clamp(Number(value) || 0, minUnit, maxUnit);
  return ((clamped - minUnit) / (maxUnit - minUnit)) * 100;
}

function targetElementSvg(element) {
  const stroke = escapeHtml(element.stroke || '#111111');
  const fill = escapeHtml(element.fill || 'none');
  switch ((element.type || '').toLowerCase()) {
    case 'line':
      return `<line x1="${element.x}" y1="${element.y}" x2="${element.x2}" y2="${element.y2}" stroke="${stroke}" />`;
    case 'rectangle':
      return `<rect x="${element.x}" y="${element.y}" width="${element.width}" height="${element.height}" stroke="${stroke}" fill="${fill}" />`;
    case 'circle':
      return `<circle cx="${element.centerX}" cy="${element.centerY}" r="${element.radius}" stroke="${stroke}" fill="${fill}" />`;
    case 'text':
      return `<text x="${element.x}" y="${element.y}" font-size="${element.fontSizeMm || 6}" text-anchor="middle" fill="${stroke}">${escapeHtml(element.text)}</text>`;
    default:
      return '';
  }
}

function createTargetArtwork(target) {
  if (target.elements) {
    const elements = target.elements.map(targetElementSvg).join('');
    return `
      <svg class="target-art custom-target-art" viewBox="0 0 ${target.widthMm} ${target.heightMm}" role="img" aria-label="${escapeHtml(target.name)} target">
        <rect width="${target.widthMm}" height="${target.heightMm}" class="custom-target-paper" />
        ${elements}
      </svg>
    `;
  }

  const rings = target.ringDiametersMm.map((diameter) => `
    <circle cx="100" cy="100" r="${diameter / 2}" class="target-ring${diameter <= target.bullDiameterMm ? ' target-bull-ring' : ''}" />
  `).join('');
  return `
    <svg class="target-art" viewBox="0 0 200 200" role="img" aria-label="${escapeHtml(target.name)} target">
      <rect width="200" height="200" class="target-paper" />
      <circle cx="100" cy="100" r="${target.bullDiameterMm / 2}" class="target-bull" />
      ${rings}
    </svg>
  `;
}

function isInsideRegion(shot, target, region) {
  const x = target.widthMm / 2 + Number(shot.X ?? shot.x ?? 0) / 100;
  const y = target.heightMm / 2 - Number(shot.Y ?? shot.y ?? 0) / 100;
  if (region.type?.toLowerCase() === 'circle') {
    return Math.hypot(x - region.centerX, y - region.centerY) <= region.radius;
  }
  return x >= region.x && x <= region.x + region.width &&
    y >= region.y && y <= region.y + region.height;
}

function getCustomScore(shot, target) {
  if (!target?.scoringRegions?.length) {
    return null;
  }
  const region = target.scoringRegions.find((candidate) => isInsideRegion(shot, target, candidate));
  return region ? { label: region.label, score: region.score } : { label: 'Miss', score: 0 };
}

function isTicTacToeTarget(target) {
  return Boolean(target?.scoringRegions?.length === 9 &&
    target.scoringRegions.every((region) => /^[A-C][1-3]$/i.test(region.label)));
}

function getShotId(shot, fallback) {
  return shot.UUID || shot.Uuid || shot.uuid || `${shot.ShotDateTime || ''}-${fallback}`;
}

function getTicTacToeGame(states, target) {
  const sortedStates = [...states].sort((a, b) => (a.Range ?? a.range) - (b.Range ?? b.range));
  const lanePlayers = new Map();
  sortedStates.forEach((state, index) => {
    lanePlayers.set(state.Range ?? state.range, index % 2 === 0 ? 'X' : 'O');
  });

  const turns = [];
  sortedStates.forEach((state) => {
    const range = state.Range ?? state.range;
    const player = lanePlayers.get(range);
    (state.Shots || []).forEach((shot, index) => {
      const region = getCustomScore(shot, target);
      turns.push({
        id: getShotId(shot, `${range}-${index}`),
        player,
        cell: region && region.label !== 'Miss' ? region.label.toUpperCase() : null,
        shot,
        timestamp: new Date(shot.ShotDateTime || 0).getTime() || 0
      });
    });
  });

  turns.sort((a, b) => a.timestamp - b.timestamp);
  const retained = { X: [], O: [] };
  const attempts = { X: 0, O: 0 };
  const cells = new Map();
  let turnIndex = 0;
  turns.forEach((turn) => {
    const expectedPlayer = turnIndex % 2 === 0 ? 'X' : 'O';
    if (turn.player !== expectedPlayer) {
      return;
    }

    turnIndex++;
    attempts[turn.player]++;
    if (attempts[turn.player] > 4) {
      const oldest = retained[turn.player].shift();
      if (oldest) {
        cells.delete(oldest.cell);
      }
    }

    if (turn.cell && !cells.has(turn.cell)) {
      retained[turn.player].push(turn);
      cells.set(turn.cell, turn.player);
    }
  });

  const activeTurns = [...retained.X, ...retained.O];
  const marksByShot = new Map(activeTurns.map((turn) => [turn.id, turn]));
  const winningLines = [
    ['A1', 'A2', 'A3'], ['B1', 'B2', 'B3'], ['C1', 'C2', 'C3'],
    ['A1', 'B1', 'C1'], ['A2', 'B2', 'C2'], ['A3', 'B3', 'C3'],
    ['A1', 'B2', 'C3'], ['A3', 'B2', 'C1']
  ];
  const winner = winningLines
    .map((line) => cells.get(line[0]) && line.every((cell) => cells.get(cell) === cells.get(line[0])) ? cells.get(line[0]) : null)
    .find(Boolean) || null;

  return {
    lanePlayers,
    marksByShot,
    cells,
    winner,
    counts: { X: retained.X.length, O: retained.O.length },
    attempts,
    nextPlayer: winner ? null : (turnIndex % 2 === 0 ? 'X' : 'O')
  };
}

function renderTicTacToeStatus(game) {
  if (!ticTacToeStatusElement) {
    return;
  }
  if (!game) {
    ticTacToeStatusElement.textContent = '';
    return;
  }
  const lanes = [...game.lanePlayers.entries()].map(([range, player]) => `${player}: lane ${range}`).join(' · ');
  ticTacToeStatusElement.textContent = game.winner
    ? `${game.winner} wins! ${lanes}`
    : `X ${game.counts.X}/4 (${game.attempts.X} shots) · O ${game.counts.O}/4 (${game.attempts.O} shots) · Next: ${game.nextPlayer}${lanes ? ` · ${lanes}` : ''}`;
}

function setConnection(isLive, label) {
  connectionStateElement.textContent = label;
  connectionDotElement.classList.toggle('live', isLive);
}

function laneCardTemplate(state, ticTacToeGame) {
  if (!state) {
    return `<article class="lane" data-range="undefined"><h3 class="lane-title">Lane undefined</h3></article>`;
  }
  const latest = state.LatestShot;
  const name = latest?.Shooter
    ? [latest.Shooter.Firstname, latest.Shooter.Lastname].filter(Boolean).join(' ')
    : 'Unknown shooter';
  const club = latest?.Shooter?.Club?.ShortName || latest?.Shooter?.Club?.Name || 'No club';
  const value = latest ? `${latest.FullValue} / ${Number(latest.DecValue).toFixed(1)}` : 'No shot yet';
  const position = latest ? `X ${latest.X}  Y ${latest.Y}` : 'Waiting for first shot';
  const time = latest ? new Date(latest.ShotDateTime).toLocaleTimeString() : '--:--:--';
  const target = activeCustomTarget || getTargetSpecification(latest || {});
  const isCustomTarget = Boolean(activeCustomTarget);
  const targetWidth = target.widthMm || 200;
  const targetHeight = target.heightMm || 200;
  const shots = state.Shots || [];
  const customTotal = activeCustomTarget
    ? shots.reduce((total, shot) => total + (getCustomScore(shot, target)?.score || 0), 0)
    : null;

  const lane = state.Range ?? state.range;
  const shotsHtml = shots.map((shot, index) => {
    const leftPct = mapCoordinateToPercent(shot.X, targetWidth);
    const topPct = 100 - mapCoordinateToPercent(shot.Y, targetHeight);
    const customScore = getCustomScore(shot, activeCustomTarget);
    const ticTacToeTurn = ticTacToeGame?.marksByShot.get(getShotId(shot, `${lane}-${index}`));
    if (ticTacToeGame && customScore?.label !== 'Miss' && !ticTacToeTurn) {
      return '';
    }
    const title = customScore
      ? `${shot.FullValue}/${Number(shot.DecValue).toFixed(1)} — ${customScore.label} (${customScore.score})`
      : `${shot.FullValue}/${Number(shot.DecValue).toFixed(1)}`;
    const markerClass = ticTacToeTurn ? ` tic-tac-toe-marker tic-tac-toe-${ticTacToeTurn.player.toLowerCase()}` : '';
    const markerText = ticTacToeTurn ? ticTacToeTurn.player : shot.FullValue;
    return `
      <div class="shot-marker${markerClass}" style="left: ${leftPct}%; top: ${topPct}%; width: ${BULLET_DIAMETER_PERCENT}%; height: ${BULLET_DIAMETER_PERCENT}%;" title="${escapeHtml(title)}">
        <span class="${ticTacToeTurn ? 'tic-tac-toe-symbol' : 'shot-value'}">${escapeHtml(markerText)}</span>
      </div>
    `;
  }).join('');

  return `
    <article class="lane" data-range="${escapeHtml(state.Range)}">
      <div class="lane-top">
        <h3 class="lane-title">Lane ${escapeHtml(state.Range)}</h3>
        <div class="lane-count">#${escapeHtml(state.ShotCount)}</div>
      </div>
      <div class="target-container" data-target="${escapeHtml(target.name)}" style="aspect-ratio: ${targetWidth} / ${targetHeight};">
        ${createTargetArtwork(target)}
        <div class="target-overlay${isCustomTarget ? ' custom-target-overlay' : ''}" style="aspect-ratio: ${targetWidth} / ${targetHeight};">
          ${shotsHtml}
        </div>
      </div>
      <div class="metric"><span>Latest result</span><strong>${escapeHtml(value)}</strong></div>
      <div class="metric"><span>Shooter</span><strong>${escapeHtml(name)}</strong></div>
      <div class="metric"><span>Club</span><strong>${escapeHtml(club)}</strong></div>
      <div class="metric"><span>Shot position</span><strong>${escapeHtml(position)}</strong></div>
      ${activeCustomTarget ? `<div class="metric"><span>Custom target score</span><strong>${customTotal}</strong></div>` : ''}
      ${ticTacToeGame ? `<div class="metric"><span>Tic-tac-toe player</span><strong>${ticTacToeGame.lanePlayers.get(lane)}</strong></div>` : ''}
      <div class="badge">Updated ${escapeHtml(time)}</div>
    </article>
  `;
}

function renderLanes(states) {
  const sorted = [...states].sort((a, b) => (a.Range ?? a.range) - (b.Range ?? b.range));
  const ticTacToeGame = isTicTacToeTarget(activeCustomTarget)
    ? getTicTacToeGame(sorted, activeCustomTarget)
    : null;
  laneMap.clear();
  lanesElement.innerHTML = sorted.map((state) => {
    laneMap.set(state.Range ?? state.range, state);
    return laneCardTemplate(state, ticTacToeGame);
  }).join('');
  rawStateElement.textContent = JSON.stringify(sorted, null, 2);
  renderTicTacToeStatus(ticTacToeGame);
}

function upsertLane(state) {
  laneMap.set(state.Range ?? state.range, state);
  renderLanes([...laneMap.values()]);
}

function setEditorTarget(target) {
  activeCustomTarget = target;
  targetNameInput.value = target.name || 'Custom target';
  targetWidthInput.value = target.widthMm || 200;
  targetHeightInput.value = target.heightMm || 200;
  targetJsonInput.value = JSON.stringify(target, null, 2);
  targetPreviewElement.style.aspectRatio = `${target.widthMm || 200} / ${target.heightMm || 200}`;
  targetPreviewElement.innerHTML = createTargetArtwork(target);
  renderLanes([...laneMap.values()]);
}

function readEditorTarget() {
  const target = JSON.parse(targetJsonInput.value);
  target.name = targetNameInput.value.trim() || 'Custom target';
  target.widthMm = Number(targetWidthInput.value);
  target.heightMm = Number(targetHeightInput.value);
  if (!Array.isArray(target.elements) || !Array.isArray(target.scoringRegions)) {
    throw new Error('Target JSON must contain elements and scoringRegions arrays.');
  }
  return target;
}

function setEditorMessage(message, isError = false) {
  targetEditorStatus.textContent = message;
  targetEditorStatus.classList.toggle('error', isError);
}

async function loadTargets() {
  const response = await fetch('/api/targets');
  if (!response.ok) {
    throw new Error(`Target list request failed: ${response.status}`);
  }
  savedTargets = await response.json();
  targetSelect.innerHTML = '<option value="">New custom target</option>' +
    savedTargets.map((target) => `<option value="${escapeHtml(target.id)}">${escapeHtml(target.name)}</option>`).join('');
}

async function loadTemplate(url) {
  const response = await fetch(url);
  if (!response.ok) {
    throw new Error(`Template request failed: ${response.status}`);
  }
  setEditorTarget(await response.json());
  setEditorMessage('Template loaded. Save it to keep it.');
}

async function saveTarget() {
  try {
    const target = readEditorTarget();
    const response = await fetch('/api/targets', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(target)
    });
    if (!response.ok) {
      const details = await response.json();
      throw new Error(details.error || `Save failed: ${response.status}`);
    }
    setEditorTarget(await response.json());
    await loadTargets();
    targetSelect.value = activeCustomTarget.id;
    setEditorMessage('Target saved and active for live scoring.');
  } catch (error) {
    setEditorMessage(error.message, true);
  }
}

async function downloadPdf() {
  try {
    if (!activeCustomTarget?.id) {
      await saveTarget();
    }
    if (!activeCustomTarget?.id) {
      throw new Error('Save the target before downloading its PDF.');
    }
    window.location.href = `/api/targets/${encodeURIComponent(activeCustomTarget.id)}/pdf`;
  } catch (error) {
    setEditorMessage(error.message, true);
  }
}

function addScoredRegion(type) {
  try {
    const target = readEditorTarget();
    if (type === 'circle') {
      target.elements.push({ type: 'circle', centerX: 100, centerY: 100, radius: 25, stroke: '#111111', fill: '#ffffff' });
      target.scoringRegions.push({ type: 'circle', label: 'Circle', score: 10, centerX: 100, centerY: 100, radius: 25 });
    } else {
      target.elements.push({ type: 'rectangle', x: 75, y: 75, width: 50, height: 50, stroke: '#111111', fill: '#ffffff' });
      target.scoringRegions.push({ type: 'rectangle', label: 'Square', score: 10, x: 75, y: 75, width: 50, height: 50 });
    }
    setEditorTarget(target);
    setEditorMessage('Scored region added. Adjust its coordinates in the JSON editor if needed.');
  } catch (error) {
    setEditorMessage(error.message, true);
  }
}

async function loadState() {
  const response = await fetch('/api/state');
  if (!response.ok) {
    throw new Error(`State request failed: ${response.status}`);
  }
  renderLanes(await response.json());
}

async function connect() {
  try {
    await loadState();
    await loadTargets();
    setConnection(true, 'Live');
  } catch (error) {
    setConnection(false, 'Disconnected');
    setEditorMessage(error.message, true);
  }

  const source = new EventSource('/api/live');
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

targetSelect.addEventListener('change', () => {
  const target = savedTargets.find((candidate) => candidate.id === targetSelect.value);
  if (target) {
    setEditorTarget(target);
    setEditorMessage('Saved target loaded.');
  }
});
document.getElementById('useStandardTargetButton').addEventListener('click', () => {
  activeCustomTarget = null;
  targetSelect.value = '';
  targetPreviewElement.style.aspectRatio = '';
  targetPreviewElement.innerHTML = '';
  renderLanes([...laneMap.values()]);
  setEditorMessage('Standard rifle/pistol target restored.');
});
document.getElementById('applyJsonButton')?.addEventListener('click', () => {
  try {
    setEditorTarget(readEditorTarget());
    setEditorMessage('JSON applied to the preview.');
  } catch (error) {
    setEditorMessage(error.message, true);
  }
});
document.getElementById('ticTacToeButton').addEventListener('click', () => loadTemplate('/api/targets/templates/tic-tac-toe'));
document.getElementById('randomNumbersButton').addEventListener('click', async () => {
  const count = Number(randomCountInput.value);
  const seed = Number(randomSeedInput.value);
  await loadTemplate(`/api/targets/templates/random-numbers?count=${count}&seed=${seed}`);
});
document.getElementById('addRectangleButton').addEventListener('click', () => addScoredRegion('rectangle'));
document.getElementById('addCircleButton').addEventListener('click', () => addScoredRegion('circle'));
document.getElementById('saveTargetButton').addEventListener('click', saveTarget);
document.getElementById('downloadPdfButton').addEventListener('click', downloadPdf);
refreshButton.addEventListener('click', loadState);

connect();
