-- Test du Maxi Panard (refonte de la Desperate AI, lot 1) : piétinement des ennemis trop gros
-- pour être écrasés, écrasement des chars et fantassins ennemis, alliés épargnés.
-- Installer la carte avec « Scripts: lot5.lua ».
Log = function(msg) print("TEST " .. DateTime.GameTime .. " : " .. msg) end
Verdict = function(ok, nom) if ok then Log("OK " .. nom) else Log("ECHEC " .. nom) end end
Pv = function(a) return a.IsDead and "détruit" or (a.Health .. "/" .. a.MaxHealth) end

WorldLoaded = function()
	local me = Player.GetPlayer("Multi0")
	local foe = Player.GetPlayer("Ennemi")
	local allie = Player.GetPlayer("Allie")
	local function cree(t, x, y, o, f)
		local a = Actor.Create(t, true, { Owner = o, Location = CPos.New(x, y), Facing = f or Angle.West })
		if a.HasProperty("Stance") then a.Stance = "HoldFire" end
		return a
	end
	local cam = function(x, y) return function() Camera.Position = WPos.New(x * 1024, y * 1024, 0) end end
	for t = 1, 900, 5 do Trigger.AfterDelay(t, cam(54, 46)) end

	-- A) Écrasement : char et fantassin ennemis sur le chemin, char allié qui bloque.
	local maxiA = cree("maxi.panard", 44, 42, me, Angle.East)
	local char = cree("2tnk", 50, 42, foe)
	local fantassin = cree("e1", 53, 42, foe)
	local charAllie = cree("2tnk", 58, 42, allie)

	-- B) Piétinement : casemate et centrale ennemies le long du chemin, casemate alliée.
	local maxiB = cree("maxi.panard", 49, 38, me, Angle.East)
	local pboxE = cree("pbox", 55, 39, foe)
	local powrE = cree("powr", 58, 36, foe)
	local pboxA = cree("pbox", 61, 39, allie)
	local pboxLoin = cree("pbox", 52, 40, foe)

	Trigger.AfterDelay(10, function()
		maxiA.Move(CPos.New(62, 42))
		maxiB.Move(CPos.New(65, 38))
	end)

	Trigger.AfterDelay(600, function()
		Log("A) char " .. Pv(char) .. ", fantassin " .. Pv(fantassin) .. ", char allié " .. Pv(charAllie))
		Verdict(char.IsDead, "Écrasement d'un char ennemi")
		-- Un fantassin peut s'écarter à temps (Crushable : WarnProbability), comme sous un char.
		Verdict(fantassin.IsDead or fantassin.Location ~= CPos.New(53, 42), "Fantassin ennemi écrasé ou forcé à s'écarter")
		Verdict(not charAllie.IsDead and charAllie.Health == charAllie.MaxHealth, "Char allié ni écrasé ni piétiné")
		Log("B) casemate " .. Pv(pboxE) .. ", centrale " .. Pv(powrE) .. ", casemate alliée " .. Pv(pboxA) .. ", casemate loin " .. Pv(pboxLoin) .. ", Maxi " .. Pv(maxiB) .. " en " .. maxiB.Location.X .. "," .. maxiB.Location.Y)
		Verdict(not pboxE.IsDead and pboxE.Health < pboxE.MaxHealth, "Piétinement d'une casemate ennemie au passage")
		Verdict(powrE.Health < powrE.MaxHealth, "Piétinement d'un bâtiment ennemi au passage")
		Verdict(pboxA.Health == pboxA.MaxHealth, "Casemate alliée épargnée")
		Verdict(pboxLoin.Health == pboxLoin.MaxHealth, "Pas de piétinement à 2 cases")
		Log("FIN")
	end)
end
