-- Test automatique de la Semelle céleste (lot 4). Installer la carte avec « Scripts: lot4.lua »
-- et un trait World temporaire TestSemelleTemp (ordres que Lua ne sait pas donner, journal des
-- états internes : soute, pont, modules, bouclier), à supprimer ensuite.
-- Règles de test : Total de la cale ramené à 1 200 $, modules installés en 100 ticks.
Log = function(msg) print("TEST " .. DateTime.GameTime .. " : " .. msg) end
Verdict = function(ok, nom) if ok then Log("OK " .. nom) else Log("ECHEC " .. nom) end end
Pv = function(a) return a.IsDead and "détruit" or (a.Health .. "/" .. a.MaxHealth) end

WorldLoaded = function()
	local me = Player.GetPlayer("Multi0")
	local allie = Player.GetPlayer("Allie")
	local foe = Player.GetPlayer("Ennemi")
	local function cree(t, x, y, o) return Actor.Create(t, true, { Owner = o or me, Location = CPos.New(x, y) }) end
	me.Cash = 5000
	allie.Cash = 20000
	foe.Cash = 0
	for _, x in ipairs({ 18, 21, 24, 27 }) do cree("apwr", x, 20) end
	for _, x in ipairs({ 18, 21 }) do cree("apwr", x, 46, allie) end

	-- A) Cale + 2 ateliers à moi + 1 atelier allié : 1 200 $ en ~20 s, payés par chacun.
	cree("cale.semelle", 30, 30)
	cree("atelier.semelle", 36, 30)
	cree("atelier.semelle", 30, 37)
	cree("atelier.semelle", 37, 37, allie)
	Trigger.AfterDelay(800, function()
		local s = me.GetActorsByType("semelle.celeste")
		Log("A) Semelles : " .. #s .. ", argent : moi " .. me.Cash .. ", allié " .. allie.Cash)
		Verdict(#s == 1, "La cale construit la Semelle")
		Verdict(me.Cash == 4200 and allie.Cash == 12600, "Chacun paie ses ateliers (moi 800 $, l'allié 400 $ + 7 000 $ de modules)")
	end)

	-- B) Semelle posée P1 (à l'allié : une seule Semelle par joueur) : railguns, modules, réparation.
	local p1 = Actor.Create("semelle.celeste.posee", true, { Owner = allie, Location = CPos.New(60, 30) })
	local proche = cree("3tnk", 62, 42, foe)
	local loin = cree("3tnk", 62, 52, foe)
	proche.Stance = "HoldFire"
	loin.Stance = "HoldFire"
	local blesse = cree("2tnk", 57, 36, allie)
	blesse.Stance = "HoldFire"
	Trigger.AfterDelay(5, function() blesse.Health = blesse.MaxHealth / 2 end)
	Trigger.AfterDelay(250, function()
		Log("B) char proche : " .. Pv(proche) .. ", char lointain : " .. Pv(loin))
		Verdict(proche.IsDead or proche.Health < proche.MaxHealth, "Railguns automatiques à 12 cases")
		Verdict(loin.Health == loin.MaxHealth, "Pas de tir auto à 20 cases")
	end)
	Trigger.AfterDelay(600, function()
		Log("B) char lointain après désignation : " .. Pv(loin) .. " ; char réparé : " .. Pv(blesse))
		Verdict(loin.IsDead or loin.Health < loin.MaxHealth, "Railgun sur cible désignée à 20 cases")
		Verdict(blesse.Health > blesse.MaxHealth / 2, "Réparation autour de la Semelle posée")
	end)

	-- C) Semelle posée P2 : soute, décollage, pose, parachutage.
	local p2 = Actor.Create("semelle.celeste.posee", true, { Owner = allie, Location = CPos.New(82, 72) })
	local troupes = {}
	for i = 0, 2 do troupes[#troupes + 1] = cree("e1", 80 + i, 80, allie) end
	troupes[#troupes + 1] = cree("2tnk", 86, 80, allie)
	troupes[#troupes + 1] = cree("2tnk", 87, 80, allie)
	Trigger.AfterDelay(5, function() for _, t in ipairs(troupes) do t.EnterTransport(p2) end end)
	Trigger.AfterDelay(300, function()
		Log("C) soute posée : " .. p2.PassengerCount)
		Verdict(p2.PassengerCount == 5, "Embarquement dans la Semelle posée")
		p2.Deploy()
	end)
	Trigger.AfterDelay(400, function()
		local s = allie.GetActorsByType("semelle.celeste")
		local vol = nil
		for _, a in ipairs(s) do if a.Location.Y > 50 then vol = a end end
		Verdict(vol ~= nil, "Décollage (posée -> en vol)")
		if vol then
			Log("C) soute en vol : " .. vol.PassengerCount)
			Verdict(vol.PassengerCount == 5, "La soute suit le décollage")
			vol.Deploy()
		end
	end)
	Trigger.AfterDelay(800, function()
		local s = allie.GetActorsByType("semelle.celeste.posee")
		local pose = nil
		for _, a in ipairs(s) do if a.Location.Y > 50 then pose = a end end
		Verdict(pose ~= nil, "Pose (en vol -> posée)")
		if pose then
			Log("C) soute reposée : " .. pose.PassengerCount)
			Verdict(pose.PassengerCount == 5, "La soute suit la pose")
			pose.Deploy()
		end
	end)
	-- parachutage : ordre donné par le trait de test vers 1000 sur la case (80,90)
	Trigger.AfterDelay(1700, function()
		local au_sol = 0
		for _, t in ipairs(troupes) do
			if not t.IsDead and t.IsInWorld and math.abs(t.Location.X - 80) <= 8 and math.abs(t.Location.Y - 90) <= 8 then au_sol = au_sol + 1 end
		end
		Log("C) parachutés près de (80,90) : " .. au_sol .. "/5")
		Verdict(au_sol == 5, "Parachutage de toute la soute, chars compris")
		Log("FIN")
	end)
end
