-- Test automatique du Fétichistan, lot 3 (Maxi Panard, pouvoirs). Installer la carte avec
-- « Scripts: lot3.lua », le brouillard activé, la charge rapide des pouvoirs (DeveloperMode
-- FastCharge) et un trait World temporaire qui lance les pouvoirs (TestFetichistanTemp,
-- à recréer puis supprimer : les pouvoirs ne se déclenchent pas depuis Lua).
Log = function(msg) print("TEST " .. DateTime.GameTime .. " : " .. msg) end
Verdict = function(ok, nom) if ok then Log("OK " .. nom) else Log("ECHEC " .. nom) end end
Pv = function(a) return a.IsDead and "détruit" or (a.Health .. "/" .. a.MaxHealth) end

WorldLoaded = function()
	local me = Player.GetPlayer("Multi0")
	local foe = Player.GetPlayer("Ennemi")
	local function bat(t, x, y, o) return Actor.Create(t, true, { Owner = o or me, Location = CPos.New(x, y) }) end
	bat("fact", 30, 72)
	for _, x in ipairs({ 34, 38, 42, 46 }) do bat("apwr", x, 80) end
	bat("dome", 30, 76)
	bat("siege.firo", 41, 72)
	bat("academie", 44, 72)
	bat("temple.pied", 35, 76)
	me.Cash = 1000
	foe.Cash = 20000

	local cam = function(x, y) return function() Camera.Position = WPos.New(x * 1024, y * 1024, 0) end end
	for t = 1, 450, 5 do Trigger.AfterDelay(t, cam(56, 44)) end
	for t = 455, 700, 5 do Trigger.AfterDelay(t, cam(64, 50)) end
	for t = 705, 1100, 5 do Trigger.AfterDelay(t, cam(62, 44)) end

	-- A) Maxi Panard : écrase un char ennemi sur son chemin, contourne un char ami.
	local maxi = Actor.Create("maxi.panard", true, { Owner = me, Location = CPos.New(44, 42), Facing = Angle.East })
	maxi.Stance = "HoldFire"
	local ennemi = Actor.Create("2tnk", true, { Owner = foe, Location = CPos.New(52, 42), Facing = Angle.West })
	ennemi.Stance = "HoldFire"
	local ami = Actor.Create("2tnk", true, { Owner = me, Location = CPos.New(58, 42), Facing = Angle.West })
	ami.Stance = "HoldFire"
	Trigger.AfterDelay(10, function() maxi.Move(CPos.New(62, 42)) end)
	Trigger.AfterDelay(500, function()
		Log("A) char ennemi : " .. Pv(ennemi) .. ", char ami : " .. Pv(ami) .. ", Maxi en " .. maxi.Location.X .. "," .. maxi.Location.Y)
		Verdict(ennemi.IsDead, "Maxi Panard écrase un char ennemi")
		Verdict(not ami.IsDead, "Maxi Panard n'écrase pas un char ami")
	end)

	-- B) Maxi Panard : coup de pied sur une centrale ennemie.
	local centrale = bat("powr", 66, 46, foe)
	Trigger.AfterDelay(510, function() maxi.Attack(centrale, true, true) end)
	Trigger.AfterDelay(1050, function()
		Log("B) centrale : " .. Pv(centrale))
		Verdict(centrale.IsDead or centrale.Health < centrale.MaxHealth / 2, "Maxi Panard : coup de pied")
	end)

	-- C) Secret bancaire (lancé au tick 100) : 10 % de 20 000 $ = 2 000 $.
	Trigger.AfterDelay(115, function()
		Log("C) argent : moi " .. me.Cash .. ", ennemi " .. foe.Cash)
		Verdict(me.Cash == 3000 and foe.Cash == 18000, "Secret bancaire")
	end)

	-- D) Réseau FIRO (tick 110) : un fantassin ennemi au bout de la carte ; vérifié par le trait.
	local lointain = Actor.Create("e1", true, { Owner = foe, Location = CPos.New(95, 58) })
	lointain.Stance = "HoldFire"

	-- E) Frappe balistique (tick 130) sur un radar ennemi.
	local radar = bat("dome", 66, 34, foe)
	Trigger.AfterDelay(700, function()
		Log("E) radar : " .. Pv(radar))
		Verdict(radar.IsDead or radar.Health < radar.MaxHealth, "Frappe balistique")
	end)

	-- F) Le Grand Pied (tick 140) : un char lourd et trois fantassins.
	local groupe = { Actor.Create("3tnk", true, { Owner = foe, Location = CPos.New(64, 52) }) }
	for i = 0, 2 do groupe[#groupe + 1] = Actor.Create("e1", true, { Owner = foe, Location = CPos.New(63 + i, 53) }) end
	for _, a in ipairs(groupe) do a.Stance = "HoldFire" end
	Trigger.AfterDelay(700, function()
		local morts = 0
		for _, a in ipairs(groupe) do if a.IsDead then morts = morts + 1 end end
		Log("F) écrasés par le Grand Pied : " .. morts .. "/4 (char : " .. Pv(groupe[1]) .. ")")
		Verdict(morts == 4, "Le Grand Pied")
	end)
	Trigger.AfterDelay(1100, function() Log("FIN") end)
end
