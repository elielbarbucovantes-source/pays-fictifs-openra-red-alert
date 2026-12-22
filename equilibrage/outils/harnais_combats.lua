-- Combats d'unités : N de A (P1) contre M de B (P2), l'un après l'autre.
Log = function(msg) print("TEST " .. DateTime.GameTime .. " : " .. msg) end
Arenes = { 18, 40, 62, 84 }
Idx = 0
Etat = "attente"
Attente = 25
Fin = 0
Unites = { {}, {} }
Valeur = function(liste)
	local v, n = 0, 0
	for _, a in ipairs(liste) do
		if not a.IsDead and a.IsInWorld then
			n = n + 1
			local ok, c = pcall(Actor.Cost, a.Type)
			if not ok then c = 0 end
			if a.MaxHealth and a.MaxHealth > 0 then v = v + c * a.Health / a.MaxHealth end
		end
	end
	return v, n
end
Nettoyer = function()
	for _, p in ipairs({ P1, P2 }) do
		for _, a in ipairs(p.GetActors()) do
			if not a.IsDead and a.Type ~= "player" then a.Destroy() end
		end
	end
end
Lancer = function()
	Idx = Idx + 1
	local c = Combats[Idx]
	if not c then
		Log("FIN_COMBATS")
		Etat = "fini"
		return
	end
	local mer = string.find(c.dom, "mer") ~= nil
	local y0 = mer and 104 or Arenes[(Idx % 4) + 1]
	Unites = { {}, {} }
	local rail = c.dom == "rail"
	if rail then
		for x = 28, 72 do
			pcall(Actor.Create, "rail", true, { Owner = P1, Location = CPos.New(x, y0) })
		end
	end
	local cotes = { { c.a, c.na, P1, 44, Angle.East }, { c.b, c.nb, P2, 60, Angle.West } }
	for i, cote in ipairs(cotes) do
		for k = 1, cote[2] do
			local dx = (k - 1) % 3
			local dy = math.floor((k - 1) / 3)
			local x = i == 1 and cote[4] - dx * 2 or cote[4] + dx * 2
			local y = y0 + dy * 3 - 3
			if rail and i == 1 then x = cote[4] - (k - 1) * 3; y = y0 end
			local ok, a = pcall(Actor.Create, cote[1], true, { Owner = cote[3], Location = CPos.New(x, y), Facing = cote[5] })
			if ok and a then
				Unites[i][#Unites[i] + 1] = a
			end
		end
	end
	local function cout(t, n) local ok, c = pcall(Actor.Cost, t); if ok then return c * n end; return 0 end
	VDepart = { cout(c.a, #Unites[1]), cout(c.b, #Unites[2]) }
	for i = 1, 2 do
		if not (rail and i == 1) then
			for _, a in ipairs(Unites[i]) do
				pcall(function() a.Hunt() end)
			end
		end
	end
	Debut = DateTime.GameTime
	Etat = "combat"
end
Tick = function()
	if Etat == "attente" then
		Attente = Attente - 1
		if Attente <= 0 then Lancer() end
		return
	end
	if Etat ~= "combat" then return end
	local t = DateTime.GameTime - Debut
	if t % 10 ~= 0 then return end
	local v1, n1 = Valeur(Unites[1])
	local v2, n2 = Valeur(Unites[2])
	-- Relance la chasse des unités restées inactives (ex. avions revenus se poser).
	if t % 250 == 0 then
		for i = 1, 2 do
			for _, a in ipairs(Unites[i]) do
				if not a.IsDead and a.IsIdle and not (Combats[Idx].dom == "rail" and i == 1) then pcall(function() a.Hunt() end) end
			end
		end
	end
	if n1 == 0 or n2 == 0 or t >= 1500 then
		local c = Combats[Idx]
		local g = "egalite"
		if n1 > 0 and n2 == 0 then g = "A" elseif n2 > 0 and n1 == 0 then g = "B"
		elseif n1 == 0 and n2 == 0 then g = "aucun" end
		Log(string.format("COMBAT|%d|%s|%d|%s|%d|%s|%s|%s|%d|%d|%d|%d|%d|%d|%d",
			Idx, c.a, c.na, c.b, c.nb, c.mode, c.dom, g, n1, n2,
			math.floor(VDepart[1]), math.floor(VDepart[2]), math.floor(v1), math.floor(v2), t))
		Nettoyer()
		Etat = "attente"
		Attente = 30
	end
end
WorldLoaded = function()
	P1 = Player.GetPlayer("P1")
	P2 = Player.GetPlayer("P2")
	Log("DEBUT_COMBATS " .. #Combats)
end
