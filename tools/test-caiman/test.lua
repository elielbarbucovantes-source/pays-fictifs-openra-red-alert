-- Test automatique du Caimán : lancement automatique, nage, retour batterie, chute à batterie vide.
Log = function(msg) print("TEST " .. DateTime.GameTime .. " : " .. msg) end

IsType = function(c, t)
	if c.X < 17 or c.Y < 17 or c.X > 110 or c.Y > 110 then return false end
	return Map.TerrainType(c) == t
end
IsLand = function(c) return IsType(c, "Clear") or IsType(c, "Road") or IsType(c, "Rough") or IsType(c, "Beach") end
IsWater = function(c) return IsType(c, "Water") end

-- Côte : 5 cases d'eau à l'ouest de c, 12 cases de terre à l'est, sur 5 de haut.
IsCoast = function(c)
	for dy = -2, 2 do
		for dx = -5, -1 do if not IsWater(CPos.New(c.X + dx, c.Y + dy)) then return false end end
		for dx = 0, 11 do if not IsLand(CPos.New(c.X + dx, c.Y + dy)) then return false end end
	end
	return true
end

Find = function(test, xmin, xmax, ymin, ymax)
	for y = ymin, ymax do
		for x = xmin, xmax do
			local c = CPos.New(x, y)
			if test(c) then return c end
		end
	end
end

Drones = function()
	return Utils.Where(Map.ActorsInWorld, function(a) return a.Type == "zancudo" and not a.IsDead end)
end

Alive = function(list)
	local n = 0
	for _, a in ipairs(list) do if not a.IsDead then n = n + 1 end end
	return n
end

WorldLoaded = function()
	local me = Player.GetPlayer("Multi0")
	local foe = Player.GetPlayer("Ennemi")

	-- Côte ouest de la carte (relevé du terrain) : mer jusqu'à x = 24, plage, puis terre.
	local cote = CPos.New(27, 62)
	Log("côte en " .. cote.X .. "," .. cote.Y)
	Camera.Position = WPos.New((cote.X + 3) * 1024, cote.Y * 1024, 0)
	for t = 5, 1900, 5 do
		Trigger.AfterDelay(t, function() Camera.Position = WPos.New((cote.X + 2) * 1024, cote.Y * 1024, 0) end)
	end

	-- 1) Lancement automatique sur 6 fantassins à 7 cases.
	local caiman = Actor.Create("caiman", true, { Owner = me, Location = CPos.New(cote.X + 2, cote.Y), Facing = Angle.East })
	local fantassins = {}
	for i = 0, 5 do
		fantassins[#fantassins + 1] = Actor.Create("e1", true, { Owner = foe, Location = CPos.New(cote.X + 9 + (i % 2), cote.Y - 2 + math.floor(i / 2)) })
		fantassins[#fantassins].Stance = "HoldFire"
	end
	caiman.Stance = "AttackAnything"
	local maxVol = 0
	for t = 5, 300, 5 do
		Trigger.AfterDelay(t, function() maxVol = math.max(maxVol, #Drones()) end)
	end
	Trigger.AfterDelay(300, function()
		local vivants = Alive(fantassins)
		Log("1) drones en vol au plus : " .. maxVol .. ", fantassins vivants : " .. vivants .. "/6")
		if maxVol >= 2 and vivants <= 2 then Log("OK lancement automatique") else Log("ECHEC lancement automatique") end
	end)

	-- 2) Retour : les drones encore en vol finissent par apponter (aucun ne reste dehors).
	Trigger.AfterDelay(600, function()
		local n = #Drones()
		Log("2) drones hors du Caimán à 600 : " .. n)
		if n == 0 then Log("OK retour à bord") else Log("ECHEC retour à bord") end

		-- 3) Nage : le Caimán part en mer, 4 cases à l'ouest de la côte.
		caiman.Move(CPos.New(cote.X - 6, cote.Y))
	end)
	Trigger.AfterDelay(900, function()
		local c = caiman.Location
		Log("3) Caimán en " .. c.X .. "," .. c.Y .. " terrain " .. Map.TerrainType(c))
		if IsWater(c) then Log("OK nage") else Log("ECHEC nage") end
		caiman.Move(CPos.New(cote.X + 2, cote.Y))
	end)

	-- 4) Batterie : un drone envoyé très loin rentre avant d'être à sec.
	--    Salve sur un char ennemi à 10 cases, puis on déroute un drone à 25 cases.
	local char
	Trigger.AfterDelay(1200, function()
		Log("4) Caimán revenu en " .. caiman.Location.X .. "," .. caiman.Location.Y)
		char = Actor.Create("3tnk", true, { Owner = foe, Location = CPos.New(cote.X + 11, cote.Y + 2) })
		char.Stance = "HoldFire"
		caiman.Stance = "HoldFire"
		-- La salve part sur un ordre « Attack » de joueur, que Lua ne sait pas donner (caiman.Attack
		-- passe par l'activité) : pour ce test, ajouter un trait World temporaire qui fait
		-- world.IssueOrder(new Order("Attack", caiman, Target.FromActor(char), false)) vers l'image 1210.
	end)
	local deroute
	Trigger.AfterDelay(1215, function()
		local d = Drones()
		Log("4) drones lancés par l'ordre d'attaque : " .. #d)
		if #d >= 1 then
			deroute = d[1]
			deroute.Stop()
			deroute.Move(CPos.New(cote.X + 2, cote.Y + 30))
		end
	end)
	local plusLoin = 0
	for t = 1220, 1600, 5 do
		Trigger.AfterDelay(t, function()
			if deroute and not deroute.IsDead and deroute.IsInWorld then
				plusLoin = math.max(plusLoin, deroute.Location.Y - cote.Y)
			end
		end)
	end
	Trigger.AfterDelay(1600, function()
		Log("4) drone dérouté : plus loin " .. plusLoin .. " cases ; détruit/rentré : " .. tostring(deroute and (deroute.IsDead or not deroute.IsInWorld)))
		Log("4) char ennemi : " .. (char.IsDead and "détruit" or ("PV " .. char.Health .. "/" .. char.MaxHealth)))
		if deroute and plusLoin < 20 and #Drones() == 0 then Log("OK retour batterie") else Log("ECHEC retour batterie") end
	end)

	-- 5) Chute : drones en vol, Caimán détruit, ils tombent quand la batterie est vide.
	Trigger.AfterDelay(1650, function()
		caiman.Stance = "AttackAnything"
		for i = 0, 3 do
			Actor.Create("e1", true, { Owner = foe, Location = CPos.New(cote.X + 7, cote.Y + 2 + i) })
		end
	end)
	Trigger.AfterDelay(1680, function()
		Log("5) drones en vol avant destruction du Caimán : " .. #Drones())
		caiman.Kill()
	end)
	Trigger.AfterDelay(1700, function() Log("5) drones encore en vol à 1700 : " .. #Drones()) end)
	Trigger.AfterDelay(1900, function()
		local n = #Drones()
		Log("5) drones encore en vol à 1900 : " .. n)
		if n == 0 then Log("OK chute batterie") else Log("ECHEC chute batterie") end
		Log("FIN")
	end)
end
