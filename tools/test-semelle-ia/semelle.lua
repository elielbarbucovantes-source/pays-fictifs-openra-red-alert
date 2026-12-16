-- Test de la Desperate AI et de la Semelle céleste : CA1 (Fétichistan, Desperate) reçoit sa cale ;
-- on suit ses ateliers, la sortie de la Semelle et sa pose en base avancée (bilan toutes les 10 s).
-- Installer dans ~/Documents/.config/openra/maps/ra/release-20231010/test-semelle-ia.
Log = function(msg) print("TEST " .. DateTime.GameTime .. " : " .. msg) end
Spawns = { CA1 = CPos.New(27, 102), CA2 = CPos.New(102, 27), AN1 = CPos.New(27, 27), AN2 = CPos.New(102, 102) }
Bilan = function()
	for _, nom in ipairs({ "CA1", "CA2" }) do
		local p = Player.GetPlayer(nom)
		local t = ""
		for _, ty in ipairs({ "cale.semelle", "atelier.semelle", "semelle.celeste", "semelle.celeste.posee" }) do
			for _, a in ipairs(p.GetActorsByType(ty)) do t = t .. ty .. "@" .. a.Location.X .. "," .. a.Location.Y .. " " end
		end
		local pr = ""
		for _, q in ipairs({ "academie", "siege.firo", "structures.fetichistan", "techlevel.high", "chantier.semelle.allie" }) do pr = pr .. q .. "=" .. tostring(p.HasPrerequisites({ q })) .. " " end
		Log(nom .. " fact=" .. #p.GetActorsByType("fact") .. " " .. pr)
		Log(nom .. " argent=" .. (p.Cash + p.Resources) .. " | " .. t)
	end
end
Tick = function()
	if DateTime.GameTime > 0 and DateTime.GameTime % 250 == 0 then Bilan() end
end
WorldLoaded = function()
	for nom, cell in pairs(Spawns) do
		local p = Player.GetPlayer(nom)
		Actor.Create("mcv", true, { Owner = p, Location = cell })
		p.Cash = 5000
	end
	local f = Player.GetPlayer("CA1")
	f.Cash = 60000
	Player.GetPlayer("CA2").Cash = 30000
	local b = { {"powr",20,96}, {"powr",23,96}, {"powr",20,92}, {"powr",23,92}, {"apwr",16,96}, {"apwr",16,92}, {"proc",30,94}, {"dome",34,96}, {"academie",34,100}, {"siege.firo",34,104}, {"cale.semelle",40,100} }
	for _, x in ipairs(b) do Actor.Create(x[1], true, { Owner = f, Location = CPos.New(x[2], x[3]) }) end
	Camera.Position = WPos.New(30 * 1024, 100 * 1024, 0)
end
