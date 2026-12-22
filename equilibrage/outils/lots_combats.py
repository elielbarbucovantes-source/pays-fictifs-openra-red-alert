# Découpe combats.json en lots (cartes combatsNNN) dans ~/openra-combats.
import json, os, shutil
import os; T=os.environ.get('TRAVAIL', os.path.expanduser('~/openra-combats/travail'))
M=os.path.expanduser('~/openra-combats/maps/ra/release-20231010')
base=M+'/combats'
f=json.load(open(T+'/combats.json'))
TAILLE=25
for k in range(int(__import__('sys').argv[1]) * TAILLE if len(__import__('sys').argv)>1 else 0,len(f),TAILLE):
    n=k//TAILLE; d=f'{M}/combats{n:03d}'
    os.makedirs(d,exist_ok=True)
    shutil.copy(base+'/map.bin',d)
    open(d+'/map.yaml','w').write(open(base+'/map.yaml').read().replace('Title: combats',f'Title: combats{n:03d}').replace('Actors:\n','Actors:\n\tActor0: mpspawn\n\t\tLocation: 8,8\n\t\tOwner: Neutral\n',1) if 'mpspawn' not in open(base+'/map.yaml').read() else open(base+'/map.yaml').read().replace('Title: combats',f'Title: combats{n:03d}'))
    lua='Combats = {\n'+''.join('\t{ a = "%s", na = %d, b = "%s", nb = %d, mode = "%s", dom = "%s" },\n'%(c['a'],c['na'],c['b'],c['nb'],c['mode'],c['dom']) for c in f[k:k+TAILLE])+'}\n'
    open(d+'/donnees.lua','w').write(lua)
    shutil.copy(T+'/combats.lua',d+'/combats.lua')
    open(d+'/rules.yaml','w').write("""World:
	LuaScript:
		Scripts: donnees.lua, combats.lua
	-SpawnStartingUnits:
	-CrateSpawner:
	-IndustrialZoneSpawner:
	TestTournoiTemp:
		Timestep: 2
Player:
	-ConquestVictoryConditions:
	Shroud:
		FogCheckboxEnabled: False
		ExploredMapCheckboxEnabled: True
""")
print((len(f)+TAILLE-1)//TAILLE,'lots')
