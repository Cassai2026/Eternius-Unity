#!/bin/sh
# Copy the animated Tripo heroes from Downloads into the game and register them.
mkdir -p Assets/Eternius/Models/Heroes
cp -u "$HOME"/Downloads/et_hero_*.glb Assets/Eternius/Models/Heroes/
python -I Tools/fix_tripo_glb.py Assets/Eternius/Models/Heroes/*.glb
unity command script eval 'UnityEditor.AssetDatabase.Refresh(UnityEditor.ImportAssetOptions.ForceSynchronousImport); return "ok";' --timeout 900
# glTFast imports clips for Mecanim by default; the game plays them as legacy clips
sed -i 's/animationMethod: 2/animationMethod: 1/' Assets/Eternius/Models/Heroes/*.glb.meta
unity command script eval 'UnityEditor.AssetDatabase.Refresh(UnityEditor.ImportAssetOptions.ForceSynchronousImport); UnityEditor.EditorApplication.ExecuteMenuItem("Eternius/Rebuild Asset Catalog"); UnityEditor.AssetDatabase.SaveAssets(); return "ok";' --timeout 900
