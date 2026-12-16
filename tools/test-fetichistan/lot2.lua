-- Test automatique du Fétichistan, lot 2 (aviation et marine). Installer la carte avec
-- « Scripts: lot2.lua » dans rules.yaml (voir l'en-tête de test.lua pour la méthode).
-- Mer à l'ouest (x 16-24, y 52-70), plage en (25-26, 68).
Log = function(msg) print("TEST " .. DateTime.GameTime .. " : " .. msg) end
Verdict = function(ok, nom) if ok then Log("OK " .. nom) else Log("ECHEC " .. nom) end end
Pv = function(a) return a.IsDead and "détruit" or (a.Health .. "/" .. a.MaxHealth) end

WorldLoaded = function()
	local me = Player.GetPlayer("Multi0")
	local foe = Player.GetPlayer("Ennemi")
	local function bat(t, x, y) return Actor.Create(t, true, { Owner = me, Location = CPos.New(x, y) }) end
	bat("fact", 30, 72)
	bat("apwr", 34, 72)
	bat("apwr", 38, 72)
	bat("dome", 30, 76)
	bat("hpad", 34, 76)
	bat("aeroport.hortielle", 37, 76)
	bat("siege.firo", 41, 72)
	bat("academie", 44, 72)
	bat("syrd", 19, 72)

	local cam = function(x, y) return function() Camera.Position = WPos.New(x * 1024, y * 1024, 0) end end
	for t = 1, 600, 5 do Trigger.AfterDelay(t, cam(24, 60)) end
	for t = 605, 1200, 5 do Trigger.AfterDelay(t, cam(60, 42)) end

	-- 0) Prérequis : chantier naval et héliport fétichistanais.
	Trigger.AfterDelay(10, function()
		local ok = me.HasPrerequisites({ "ships.fetichistan", "aircraft.fetichistan", "aeroport.hortielle" })
		Log("0) ships/aircraft.fetichistan, aeroport : " .. tostring(ok))
		Verdict(ok, "prérequis air et mer")
	end)

	-- A) Semelle : torpille un destroyer ennemi à 8 cases.
	local semelle = Actor.Create("semelle", true, { Owner = me, Location = CPos.New(19, 64), Facing = Angle.North })
	semelle.Stance = "HoldFire"
	local dd = Actor.Create("dd", true, { Owner = foe, Location = CPos.New(19, 56), Facing = Angle.South })
	dd.Stance = "HoldFire"
	Trigger.AfterDelay(20, function() semelle.Attack(dd, true, true) end)
	Trigger.AfterDelay(400, function()
		Log("A) destroyer : " .. Pv(dd))
		Verdict(dd.IsDead or dd.Health < dd.MaxHealth / 2, "Semelle")
	end)

	-- B) Ongle : frappe une centrale ennemie à terre, à 17 cases.
	local ongle = Actor.Create("ongle", true, { Owner = me, Location = CPos.New(21, 60), Facing = Angle.East })
	ongle.Stance = "HoldFire"
	local centrale = Actor.Create("powr", true, { Owner = foe, Location = CPos.New(38, 58) })
	Trigger.AfterDelay(30, function() ongle.Attack(centrale, true, true) end)
	Trigger.AfterDelay(500, function()
		Log("B) centrale : " .. Pv(centrale))
		Verdict(centrale.IsDead or centrale.Health < centrale.MaxHealth, "Ongle")
	end)

	-- C) Bunion : abat un hélicoptère qui survole la mer.
	local bunion = Actor.Create("bunion", true, { Owner = me, Location = CPos.New(22, 54), Facing = Angle.North })
	local hind
	Trigger.AfterDelay(60, function()
		hind = Actor.Create("hind", true, { Owner = foe, Location = CPos.New(40, 52) })
		hind.Stance = "HoldFire"
		hind.Move(CPos.New(18, 52))
	end)
	Trigger.AfterDelay(500, function()
		Log("C) Hind : " .. Pv(hind))
		Verdict(hind.IsDead, "Bunion")
	end)

	-- D) Pantoufle : embarque 3 agents, plonge, les débarque sur la plage.
	local pantoufle = Actor.Create("pantoufle", true, { Owner = me, Location = CPos.New(18, 68), Facing = Angle.East })
	local agents = {}
	for i = 1, 3 do
		agents[i] = Actor.Create("agent.firo", false, { Owner = me })
		pantoufle.LoadPassenger(agents[i])
	end
	Trigger.AfterDelay(5, function()
		Log("D) passagers : " .. pantoufle.PassengerCount)
		pantoufle.Move(CPos.New(24, 68))
		pantoufle.UnloadPassengers()
	end)
	Trigger.AfterDelay(560, function()
		local aTerre = 0
		for _, a in ipairs(agents) do
			if a.IsInWorld and not a.IsDead and Map.TerrainType(a.Location) ~= "Water" then aTerre = aTerre + 1 end
			Log("D) agent en " .. a.Location.X .. "," .. a.Location.Y .. " (" .. Map.TerrainType(a.Location) .. ")")
		end
		Log("D) agents débarqués : " .. aTerre .. "/3, passagers restants : " .. pantoufle.PassengerCount)
		Verdict(aTerre == 3, "Pantoufle")
	end)

	-- E) Plante : abat un hélicoptère au-dessus de la plaine.
	local plante
	local heli
	Trigger.AfterDelay(600, function()
		plante = Actor.Create("plante", true, { Owner = me, Location = CPos.New(48, 42), Facing = Angle.East })
		heli = Actor.Create("heli", true, { Owner = foe, Location = CPos.New(70, 42) })
		heli.Stance = "HoldFire"
		heli.Move(CPos.New(64, 42))
		Trigger.AfterDelay(20, function() plante.Attack(heli, true, true) end)
	end)
	Trigger.AfterDelay(1000, function()
		Log("E) Longbow : " .. Pv(heli))
		Verdict(heli.IsDead, "Plante")
	end)

	-- F) Talon d'Achille : deux missiles sur un char lourd.
	local talon
	local char = Actor.Create("3tnk", true, { Owner = foe, Location = CPos.New(66, 48), Facing = Angle.West })
	char.Stance = "HoldFire"
	Trigger.AfterDelay(600, function()
		talon = Actor.Create("talon.achille", true, { Owner = me, Location = CPos.New(48, 48), Facing = Angle.East })
		Trigger.AfterDelay(20, function() talon.Attack(char, true, true) end)
	end)
	Trigger.AfterDelay(1000, function()
		Log("F) char lourd : " .. Pv(char))
		Verdict(char.IsDead or char.Health < char.MaxHealth / 2, "Talon d'Achille")
	end)

	-- G) Mollet : décolle de l'héliport (ici : créé en vol) et rejoint sa position.
	local mollet
	Trigger.AfterDelay(600, function()
		mollet = Actor.Create("mollet", true, { Owner = me, Location = CPos.New(50, 36) })
		mollet.Move(CPos.New(60, 36))
	end)
	Trigger.AfterDelay(1000, function()
		local d = math.abs(mollet.Location.X - 60) + math.abs(mollet.Location.Y - 36)
		Log("G) Mollet en " .. mollet.Location.X .. "," .. mollet.Location.Y .. ", altitude " .. mollet.CenterPosition.Z)
		Verdict(not mollet.IsDead and d <= 2 and mollet.CenterPosition.Z > 0, "Mollet")
		Log("FIN")
	end)
end
