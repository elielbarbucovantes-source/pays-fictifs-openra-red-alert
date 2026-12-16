-- Test automatique de Hobie : pose du gâteau, attraction, prélèvement, ordres ignorés,
-- mangeurs sans effet sur le gâteau, fin du gâteau, recharge après destruction.
-- Nécessite le trait World temporaire TestHobieTemp (ordres « PoserGateau » aux images
-- 50, 60, 1050, 1120 et 1350). Règles du test : Bites 120, ChargeDelay 200, StartCharged.
Log = function(msg) print("TEST " .. DateTime.GameTime .. " : " .. msg) end

Gateaux = function()
	return Utils.Where(Map.ActorsInWorld, function(a) return a.Type == "gateau.hobie" and not a.IsDead end)
end

Dist = function(a, c)
	local dx, dy = a.Location.X - c.X, a.Location.Y - c.Y
	return math.sqrt(dx * dx + dy * dy)
end

Verdict = function(ok, nom) if ok then Log("OK " .. nom) else Log("ECHEC " .. nom) end end

WorldLoaded = function()
	local me = Player.GetPlayer("Multi0")
	local foe = Player.GetPlayer("Ennemi")
	me.Cash = 5000
	foe.Cash = 5000

	-- Plaine dégagée au nord de la carte (relevé du terrain).
	local g = CPos.New(62, 42)            -- case du gâteau (= case de Hobie)
	for t = 1, 1500, 5 do
		Trigger.AfterDelay(t, function() Camera.Position = WPos.New(g.X * 1024 + 4096, g.Y * 1024, 0) end)
	end

	local hobie = Actor.Create("hobie", true, { Owner = me, Location = g })
	local miens = Actor.Create("e1", true, { Owner = me, Location = CPos.New(g.X - 4, g.Y) })
	local ennemis = {}
	for i = 0, 2 do
		ennemis[#ennemis + 1] = Actor.Create("e1", true, { Owner = foe, Location = CPos.New(g.X + 6, g.Y - 1 + i) })
	end
	ennemis[#ennemis + 1] = Actor.Create("3tnk", true, { Owner = foe, Location = CPos.New(g.X + 8, g.Y + 3), Facing = Angle.West })
	ennemis[#ennemis + 1] = Actor.Create("2tnk", true, { Owner = foe, Location = CPos.New(g.X + 7, g.Y - 3), Facing = Angle.West })
	local loin = Actor.Create("3tnk", true, { Owner = foe, Location = CPos.New(g.X - 15, g.Y + 2), Facing = Angle.East })
	for _, a in ipairs(ennemis) do a.Stance = "HoldFire" end
	loin.Stance = "HoldFire"
	miens.Stance = "HoldFire"
	local loinDepart = loin.Location

	-- 1) Un seul gâteau malgré deux ordres (images 50 et 60).
	local gateau
	Trigger.AfterDelay(80, function()
		local l = Gateaux()
		Log("1) gâteaux : " .. #l)
		gateau = l[1]
		Verdict(#l == 1 and gateau.Location.X == g.X and gateau.Location.Y == g.Y, "un seul gâteau, sur la case de Hobie")
	end)

	-- 2) Attraction : tous les terrestres à 10 cases mangent, le char lointain (15 cases) ne bouge pas.
	local cashMoi, cashLui
	Trigger.AfterDelay(330, function()
		local pres = 0
		for _, a in ipairs(ennemis) do if Dist(a, g) <= 3 then pres = pres + 1 end end
		Log("2) ennemis à 3 cases du gâteau : " .. pres .. "/5, mon fantassin à " .. Dist(miens, g) .. ", lointain déplacé : " .. tostring(loin.Location ~= loinDepart))
		Verdict(pres == 5 and Dist(miens, g) <= 3 and loin.Location == loinDepart, "attraction")
		cashMoi, cashLui = me.Cash, foe.Cash
		-- les ordres sont ignorés : on tente de les éloigner, et les ennemis passent en attaque libre
		for _, a in ipairs(ennemis) do
			a.Stance = "AttackAnything"
			a.Move(CPos.New(g.X + 14, g.Y))
		end
		ennemis[1].Attack(gateau, true, true)
		miens.Move(CPos.New(g.X - 12, g.Y))
	end)

	-- 3) Prélèvement : 5 mangeurs ennemis × 3 $ × 4 s = 60 $ (± une seconde).
	Trigger.AfterDelay(430, function()
		local gain, perte = me.Cash - cashMoi, cashLui - foe.Cash
		Log("3) en 4 s : gain " .. gain .. " $, perte ennemie " .. perte .. " $")
		Verdict(gain == perte and gain >= 45 and gain <= 75, "prélèvement 3 $/s par mangeur")
		local pres = 0
		for _, a in ipairs(ennemis) do if not a.IsDead and Dist(a, g) <= 3 then pres = pres + 1 end end
		Log("3) ennemis toujours au gâteau malgré l'ordre : " .. pres .. ", mon fantassin à " .. Dist(miens, g))
		Verdict(pres == 5 and Dist(miens, g) <= 3, "ordres ignorés")
		Log("3) gâteau PV " .. gateau.Health .. "/" .. gateau.MaxHealth .. ", Hobie PV " .. hobie.Health .. "/" .. hobie.MaxHealth)
		Verdict(gateau.Health == gateau.MaxHealth, "les mangeurs n'abîment pas le gâteau")
		Verdict(hobie.Health == hobie.MaxHealth, "les mangeurs ne tirent pas")
		Log("3) attitude d'un mangeur : " .. ennemis[4].Stance)
		-- le joueur change d'attitude pendant le repas : c'est celle-là qui sera rendue
		for _, x in ipairs(ennemis) do x.Stance = "ReturnFire" end
	end)

	-- 4) Fin : 120 bouchées à 6 mangeurs → fini en ~20 s ; les unités redeviennent libres.
	Trigger.AfterDelay(950, function()
		Log("4) gâteaux restants : " .. #Gateaux() .. ", attitude rendue : " .. ennemis[4].Stance)
		Verdict(#Gateaux() == 0, "gâteau mangé")
		Verdict(ennemis[4].Stance == "ReturnFire", "attitude rendue")
		Log("4) Hobie vivante : " .. tostring(not hobie.IsDead))
		for _, a in ipairs(ennemis) do
			if not a.IsDead then a.Stance = "HoldFire"; a.Move(CPos.New(g.X + 14, g.Y)) end
		end
	end)
	Trigger.AfterDelay(1090, function()
		local loin_ = 0
		for _, a in ipairs(ennemis) do if not a.IsDead and Dist(a, g) >= 6 then loin_ = loin_ + 1 end end
		Log("4) ennemis repartis : " .. loin_)
		Verdict(loin_ >= 3, "unités libérées")
	end)

	-- 5) Gâteau détruit (1100) : l'ordre de 1120 est refusé, celui de 1350 (≥ 200 images après) accepté.
	Trigger.AfterDelay(1100, function()
		local l = Gateaux()
		Log("5) gâteau posé à 1050 : " .. #l)
		if #l > 0 then l[1].Kill() end
	end)
	Trigger.AfterDelay(1140, function()
		Log("5) gâteaux après l'ordre de 1120 : " .. #Gateaux())
		Verdict(#Gateaux() == 0, "recharge après destruction")
	end)
	Trigger.AfterDelay(1370, function()
		Log("5) gâteaux après l'ordre de 1350 : " .. #Gateaux())
		Verdict(#Gateaux() == 1, "nouveau gâteau après 2 min (ici 200 images)")
		Log("FIN")
	end)
end
