-- Test automatique du Fétichistan (lot 1) : prérequis de la faction, Sandale (un missile,
-- une unité détruite), Phalange (piratage 20 s), Cheville, Coup de Pied, Durillon,
-- Orteil-7, intérêts de la Banque d'Hortielle. Captures d'écran : Game.TakeScreenshot
-- n'existe pas en Lua ; regarder la partie ou ajouter un trait World temporaire.
Log = function(msg) print("TEST " .. DateTime.GameTime .. " : " .. msg) end
Verdict = function(ok, nom) if ok then Log("OK " .. nom) else Log("ECHEC " .. nom) end end

WorldLoaded = function()
	local me = Player.GetPlayer("Multi0")
	local foe = Player.GetPlayer("Ennemi")
	foe.Cash = 5000
	Log("faction : " .. me.Faction)

	-- Base fétichistanaise (sans raffinerie : pas de récolte pendant le test des intérêts).
	local base = {}
	local function bat(t, x, y) base[#base + 1] = Actor.Create(t, true, { Owner = me, Location = CPos.New(x, y) }) return base[#base] end
	bat("fact", 22, 72)
	bat("apwr", 26, 72)
	bat("apwr", 30, 72)
	bat("apwr", 38, 72)
	bat("tent", 34, 72)
	bat("weap", 22, 77)
	bat("dome", 26, 77)
	bat("siege.firo", 29, 77)
	bat("academie", 32, 77)
	local banque = bat("banque.hortielle", 35, 77)
	me.Cash = 10000

	local plaine = CPos.New(62, 42)
	local cam = function(c) return function() Camera.Position = WPos.New(c.X * 1024, c.Y * 1024, 0) end end
	for t = 1, 700, 5 do Trigger.AfterDelay(t, cam(plaine)) end
	for t = 705, 1100, 5 do Trigger.AfterDelay(t, cam(CPos.New(40, 54))) end
	for t = 1105, 1600, 5 do Trigger.AfterDelay(t, cam(CPos.New(30, 77))) end

	-- 0) Prérequis : caserne, usine et chantier fétichistanais ; unités génériques masquées.
	Trigger.AfterDelay(10, function()
		local p = me.HasPrerequisites({ "structures.fetichistan", "infantry.fetichistan", "vehicles.fetichistan", "structures.allies" })
		Log("0) prérequis fétichistanais : " .. tostring(p) .. ", vehicles.allies : " .. tostring(me.HasPrerequisites({ "vehicles.allies" })))
		Verdict(p and not me.HasPrerequisites({ "vehicles.allies" }), "base de la faction")
	end)

	-- A) Sandale : un missile détruit un Mammouth (4tnk) à 14 cases.
	local sandale = Actor.Create("sandale", true, { Owner = me, Location = CPos.New(50, 40), Facing = Angle.East })
	sandale.Stance = "HoldFire"
	local mammouth = Actor.Create("4tnk", true, { Owner = foe, Location = CPos.New(64, 40), Facing = Angle.West })
	mammouth.Stance = "HoldFire"
	Trigger.AfterDelay(20, function() sandale.Attack(mammouth, true, true) end)
	Trigger.AfterDelay(160, function()
		Log("A) Mammouth : " .. (mammouth.IsDead and "détruit" or ("PV " .. mammouth.Health .. "/" .. mammouth.MaxHealth)))
		Verdict(mammouth.IsDead, "Sandale : une unité, un missile")
	end)

	-- B) Phalange : pirate un char ennemi (3tnk) à 4 cases ; il revient à l'ennemi après 20 s.
	local phalange = Actor.Create("phalange", true, { Owner = me, Location = CPos.New(58, 46), Facing = Angle.East })
	phalange.Stance = "HoldFire"
	local char = Actor.Create("3tnk", true, { Owner = foe, Location = CPos.New(62, 46), Facing = Angle.West })
	char.Stance = "HoldFire"
	Trigger.AfterDelay(20, function() phalange.Attack(char, true, true) end)
	Trigger.AfterDelay(120, function()
		Log("B) propriétaire du char piraté : " .. char.Owner.Name)
		Verdict(char.Owner == me, "Phalange : piratage")
		phalange.Stop()
		phalange.Stance = "HoldFire"
	end)
	Trigger.AfterDelay(680, function()
		Log("B) propriétaire 20 s plus tard : " .. char.Owner.Name)
		Verdict(char.Owner == foe, "Phalange : fin du piratage")
	end)

	-- C) Cheville : abat un fantassin d'une balle à 8 cases.
	local cheville = Actor.Create("cheville", true, { Owner = me, Location = CPos.New(54, 37), Facing = Angle.East })
	cheville.Stance = "HoldFire"
	local cible = Actor.Create("e1", true, { Owner = foe, Location = CPos.New(62, 37) })
	cible.Stance = "HoldFire"
	Trigger.AfterDelay(20, function() cheville.Attack(cible, true, true) end)
	Trigger.AfterDelay(140, function()
		Log("C) fantassin : " .. (cible.IsDead and "abattu" or ("PV " .. cible.Health)))
		Verdict(cible.IsDead, "Cheville : une balle")
	end)

	-- D) Coup de Pied : écrase les fantassins au contact.
	Actor.Create("coup.de.pied", true, { Owner = me, Location = CPos.New(70, 44) })
	local pietons = {}
	for i = 0, 2 do
		pietons[#pietons + 1] = Actor.Create("e1", true, { Owner = foe, Location = CPos.New(71 + (i % 2), 45 + math.floor(i / 2)) })
		pietons[#pietons].Stance = "HoldFire"
	end
	Trigger.AfterDelay(300, function()
		local n = 0
		for _, a in ipairs(pietons) do if a.IsDead then n = n + 1 end end
		Log("D) fantassins écrasés : " .. n .. "/3")
		Verdict(n == 3, "Coup de Pied")
	end)

	-- E) Durillon : abat un hélicoptère qui survole la base.
	Actor.Create("durillon", true, { Owner = me, Location = CPos.New(36, 58) })
	local hind
	Trigger.AfterDelay(720, function()
		hind = Actor.Create("hind", true, { Owner = foe, Location = CPos.New(36, 70) })
		hind.Stance = "HoldFire"
		hind.Move(CPos.New(36, 50))
	end)
	Trigger.AfterDelay(1050, function()
		Log("E) Hind : " .. (hind.IsDead and "abattu" or ("PV " .. hind.Health .. "/" .. hind.MaxHealth)))
		Verdict(hind.IsDead, "Durillon")
	end)

	-- F) Orteil-7 : frappe une centrale ennemie à 16 cases.
	local orteil = Actor.Create("orteil7", true, { Owner = me, Location = CPos.New(48, 47), Facing = Angle.East })
	orteil.Stance = "HoldFire"
	local centrale = Actor.Create("powr", true, { Owner = foe, Location = CPos.New(64, 48) })
	Trigger.AfterDelay(30, function() orteil.Attack(centrale, true, true) end)
	Trigger.AfterDelay(450, function()
		Log("F) centrale ennemie : " .. (centrale.IsDead and "détruite" or ("PV " .. centrale.Health .. "/" .. centrale.MaxHealth)))
		Verdict(centrale.IsDead or centrale.Health < centrale.MaxHealth, "Orteil-7")
	end)

	-- G) Banque d'Hortielle : 2 % de 10 000 $ au bout d'une minute = 200 $.
	local avant
	Trigger.AfterDelay(1490, function() avant = me.Cash end)
	Trigger.AfterDelay(1620, function()
		Log("G) argent : " .. avant .. " -> " .. me.Cash)
		Verdict(me.Cash - avant == math.min(250, math.floor(avant * 2 / 100)), "intérêts de la banque")
		Log("FIN")
	end)
end
