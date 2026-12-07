(() => {
    const state = {
        tournaments: [],
        activeId: null,
        activeTournament: null
    };

    const scoreModalEl = document.getElementById("scoreModal");
    const createModalEl = document.getElementById("createModal");
    const scoreModal = scoreModalEl ? new bootstrap.Modal(scoreModalEl) : null;
    const createModal = createModalEl ? new bootstrap.Modal(createModalEl) : null;

    const sampleNames = [
        ["Nova Strike", "NVA"], ["Pixel Foxes", "PFX"], ["Apex Cobras", "APX"], ["Cobalt Titans", "CBT"],
        ["Vortex Crew", "VTX"], ["Solaris Five", "SOL"], ["Iron Owls", "IRN"], ["Pulse Runners", "PLS"],
        ["Crimson Hawks", "CRM"], ["Neon Drifters", "NEO"], ["Glacier Bears", "GLC"], ["Shadow Knights", "SHD"],
        ["Thunderbolts", "THN"], ["Quantum Leap", "QNT"], ["Silver Sparks", "SLV"], ["Echo Wolves", "ECH"]
    ];

    function escapeHtml(text) {
        if (text == null) return "";
        return String(text)
            .replaceAll("&", "&amp;")
            .replaceAll("<", "&lt;")
            .replaceAll(">", "&gt;")
            .replaceAll('"', "&quot;");
    }

    async function checkHealth() {
        const badge = document.getElementById("healthBadge");
        try {
            const res = await fetch("/health");
            if (res.ok) {
                badge.textContent = "Azure / DB Healthy";
                badge.className = "bf-pill bf-pill-healthy";
            } else {
                badge.textContent = "DB Unhealthy";
                badge.className = "bf-pill bf-pill-unhealthy";
            }
        } catch {
            badge.textContent = "API Offline";
            badge.className = "bf-pill bf-pill-unhealthy";
        }
    }

    async function loadTournaments(selectId = null) {
        const res = await fetch("/api/tournaments");
        state.tournaments = await res.json();
        renderTournamentList();

        if (selectId) {
            state.activeId = selectId;
        } else if (!state.activeId && state.tournaments.length > 0) {
            state.activeId = state.tournaments[0].id;
        } else if (state.activeId && !state.tournaments.some(t => t.id === state.activeId)) {
            state.activeId = state.tournaments.length > 0 ? state.tournaments[0].id : null;
        }

        if (state.activeId) {
            await loadTournamentDetail(state.activeId);
        } else {
            showEmptyState();
        }
    }

    async function loadTournamentDetail(id) {
        const res = await fetch(`/api/tournaments/${id}`);
        if (!res.ok) {
            showEmptyState();
            return;
        }
        state.activeId = id;
        state.activeTournament = await res.json();
        renderTournamentList();
        renderActiveTournament();
    }

    function showEmptyState() {
        document.getElementById("emptyState").classList.remove("d-none");
        document.getElementById("tournamentView").classList.add("d-none");
    }

    function renderTournamentList() {
        const container = document.getElementById("tournamentList");
        if (state.tournaments.length === 0) {
            container.innerHTML = `<div class="text-secondary small">No tournaments yet. Click "+ New Tournament".</div>`;
            return;
        }

        container.innerHTML = state.tournaments.map(t => {
            const isActive = t.id === state.activeId;
            const statusClass = t.status === "Completed" ? "bf-pill-completed" : "bf-pill-progress";
            const champLine = t.championName
                ? `<div class="small text-success mt-1 fw-semibold">Winner: ${escapeHtml(t.championName)}</div>`
                : "";
            return `
                <button type="button" class="bf-list-card ${isActive ? "active" : ""}" data-id="${t.id}">
                    <div class="d-flex justify-content-between align-items-start gap-2">
                        <div class="fw-semibold text-truncate">${escapeHtml(t.name)}</div>
                        <span class="bf-pill ${statusClass}">${escapeHtml(t.status)}</span>
                    </div>
                    <div class="small text-secondary mt-1">
                        ${escapeHtml(t.gameOrSport)} &middot; ${t.participantCount} seeds &middot; ${t.completedMatches}/${t.totalPlayableMatches} matches
                    </div>
                    ${champLine}
                </button>`;
        }).join("");

        container.querySelectorAll(".bf-list-card").forEach(btn => {
            btn.addEventListener("click", () => loadTournamentDetail(btn.dataset.id));
        });
    }

    function roundTitle(round, totalRounds) {
        const diff = totalRounds - round;
        if (diff === 0) return "Championship Final";
        if (diff === 1) return "Semifinals";
        if (diff === 2) return "Quarterfinals";
        return `Round ${round}`;
    }

    function renderActiveTournament() {
        const t = state.activeTournament;
        if (!t) return showEmptyState();

        document.getElementById("emptyState").classList.add("d-none");
        document.getElementById("tournamentView").classList.remove("d-none");

        document.getElementById("tvName").textContent = t.name;
        const statusEl = document.getElementById("tvStatus");
        statusEl.textContent = t.status;
        statusEl.className = `bf-pill ${t.status === "Completed" ? "bf-pill-completed" : "bf-pill-progress"}`;

        const playable = t.matches.filter(m => m.status !== "Bye");
        const done = playable.filter(m => m.status === "Completed");
        document.getElementById("tvGame").textContent = t.gameOrSport;
        document.getElementById("tvSeeds").textContent = `${t.participantCount} Seeds (${t.bracketSlots}-slot bracket)`;
        document.getElementById("tvProgress").textContent = `${done.length} of ${playable.length} matches completed`;

        const banner = document.getElementById("championBanner");
        if (t.status === "Completed" && t.championName) {
            banner.classList.remove("d-none");
            document.getElementById("championName").textContent = t.championName;
        } else {
            banner.classList.add("d-none");
        }

        const tree = document.getElementById("bracketTree");
        let html = "";
        for (let r = 1; r <= t.totalRounds; r++) {
            const roundMatches = t.matches.filter(m => m.round === r);
            html += `<div class="bf-round-col">
                <div class="bf-round-title">${escapeHtml(roundTitle(r, t.totalRounds))}</div>
                <div class="bf-round-matches">
                    ${roundMatches.map(renderMatchCard).join("")}
                </div>
            </div>`;
        }
        tree.innerHTML = html;

        tree.querySelectorAll(".bf-match-card.ready").forEach(card => {
            card.addEventListener("click", () => openScoreModal(card.dataset.matchId));
        });
    }

    function renderSlot(name, seed, score, isWinner, isByeMissing) {
        if (!name) {
            const label = isByeMissing ? "BYE" : "TBD";
            return `<div class="bf-slot tbd"><span>${label}</span><span>-</span></div>`;
        }
        return `<div class="bf-slot ${isWinner ? "winner" : ""}">
            <span class="text-truncate"><span class="bf-seed">#${seed}</span>${escapeHtml(name)}</span>
            <span class="bf-score">${score ?? "-"}</span>
        </div>`;
    }

    function renderMatchCard(m) {
        const isReady = m.status === "Ready";
        const isBye = m.status === "Bye";
        const actionHint = isReady ? `<span class="text-warning fw-bold">Click to Score</span>` : escapeHtml(m.status);
        const slotA = renderSlot(m.participantAName, m.participantASeed, m.scoreA, m.winnerId && m.winnerId === m.participantAId, isBye);
        const slotB = renderSlot(m.participantBName, m.participantBSeed, m.scoreB, m.winnerId && m.winnerId === m.participantBId, isBye);

        return `<div class="bf-match-card ${isReady ? "ready" : ""}" data-match-id="${m.id}">
            <div class="bf-match-header">
                <span>${escapeHtml(m.label)}</span>
                ${actionHint}
            </div>
            ${slotA}
            ${slotB}
        </div>`;
    }

    function openScoreModal(matchId) {
        const match = state.activeTournament?.matches.find(m => m.id === matchId);
        if (!match) return;

        document.getElementById("scoreMatchId").value = match.id;
        document.getElementById("scoreModalTitle").textContent = `Record Score · ${match.label}`;
        document.getElementById("scoreALabel").textContent = match.participantAName;
        document.getElementById("scoreASeed").textContent = `Seed #${match.participantASeed}`;
        document.getElementById("scoreBLabel").textContent = match.participantBName;
        document.getElementById("scoreBSeed").textContent = `Seed #${match.participantBSeed}`;
        document.getElementById("scoreAInput").value = "";
        document.getElementById("scoreBInput").value = "";
        document.getElementById("scoreError").classList.add("d-none");
        scoreModal?.show();
    }

    function renderParticipantRows() {
        const count = parseInt(document.getElementById("createCount").value, 10);
        const container = document.getElementById("participantInputs");
        const existing = Array.from(container.querySelectorAll("input[data-seed]")).map(el => el.value);

        let html = "";
        for (let seed = 1; seed <= count; seed++) {
            const val = existing[seed - 1] ?? "";
            html += `<div class="col-md-6">
                <div class="input-group input-group-sm">
                    <span class="input-group-text bf-input fw-bold">#${seed}</span>
                    <input type="text" class="form-control bf-input" data-seed="${seed}" placeholder="Seed ${seed} Name" value="${escapeHtml(val)}" required maxlength="80" />
                </div>
            </div>`;
        }
        container.innerHTML = html;
    }

    function fillSampleParticipants() {
        const count = parseInt(document.getElementById("createCount").value, 10);
        if (!document.getElementById("createName").value.trim()) {
            document.getElementById("createName").value = `Spring ${count}-Seed Championship`;
        }
        if (!document.getElementById("createGame").value.trim()) {
            document.getElementById("createGame").value = "Ping Pong";
        }
        document.querySelectorAll("#participantInputs input[data-seed]").forEach((input, idx) => {
            input.value = sampleNames[idx]?.[0] ?? `Team ${idx + 1}`;
        });
    }

    document.getElementById("scoreForm")?.addEventListener("submit", async (e) => {
        e.preventDefault();
        const errEl = document.getElementById("scoreError");
        errEl.classList.add("d-none");

        const matchId = document.getElementById("scoreMatchId").value;
        const scoreA = parseInt(document.getElementById("scoreAInput").value, 10);
        const scoreB = parseInt(document.getElementById("scoreBInput").value, 10);

        if (scoreA === scoreB) {
            errEl.textContent = "Single-elimination matches cannot end in a tie.";
            errEl.classList.remove("d-none");
            return;
        }

        const res = await fetch(`/api/matches/${matchId}/score`, {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ scoreA, scoreB })
        });

        if (!res.ok) {
            const payload = await res.json().catch(() => ({}));
            errEl.textContent = payload.error || "Failed to submit score.";
            errEl.classList.remove("d-none");
            return;
        }

        state.activeTournament = await res.json();
        scoreModal?.hide();
        await loadTournaments(state.activeTournament.id);
    });

    document.getElementById("createForm")?.addEventListener("submit", async (e) => {
        e.preventDefault();
        const errEl = document.getElementById("createError");
        errEl.classList.add("d-none");

        const participants = Array.from(document.querySelectorAll("#participantInputs input[data-seed]"))
            .map(el => ({
                seed: parseInt(el.dataset.seed, 10),
                name: el.value.trim(),
                tag: null
            }));

        const res = await fetch("/api/tournaments", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({
                name: document.getElementById("createName").value.trim(),
                gameOrSport: document.getElementById("createGame").value.trim(),
                participants
            })
        });

        if (!res.ok) {
            const payload = await res.json().catch(() => ({}));
            errEl.textContent = payload.error || "Failed to create tournament.";
            errEl.classList.remove("d-none");
            return;
        }

        const created = await res.json();
        createModal?.hide();
        document.getElementById("createForm").reset();
        renderParticipantRows();
        await loadTournaments(created.id);
    });

    document.getElementById("resetBracketBtn")?.addEventListener("click", async () => {
        if (!state.activeId) return;
        const res = await fetch(`/api/tournaments/${state.activeId}/reset`, { method: "POST" });
        if (res.ok) {
            await loadTournaments(state.activeId);
        }
    });

    document.getElementById("deleteBracketBtn")?.addEventListener("click", async () => {
        if (!state.activeId) return;
        const res = await fetch(`/api/tournaments/${state.activeId}`, { method: "DELETE" });
        if (res.ok) {
            state.activeId = null;
            await loadTournaments();
        }
    });

    const openCreate = () => {
        document.getElementById("createError").classList.add("d-none");
        renderParticipantRows();
        createModal?.show();
    };

    document.getElementById("openCreateModalBtn")?.addEventListener("click", openCreate);
    document.getElementById("emptyCreateBtn")?.addEventListener("click", openCreate);
    document.getElementById("createCount")?.addEventListener("change", renderParticipantRows);
    document.getElementById("fillSampleBtn")?.addEventListener("click", fillSampleParticipants);
    document.getElementById("refreshListBtn")?.addEventListener("click", () => loadTournaments(state.activeId));

    checkHealth();
    loadTournaments();
})();
