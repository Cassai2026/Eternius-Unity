#!/bin/sh
# Copy the animated Tripo characters from Downloads into the game and register them.
# the lava lizard's walk sinks through the floor, so only its still body is used
for f in "$HOME"/Downloads/et_*_anim.glb; do
  case "$f" in *lava_lizard*) ;; *) cp -u "$f" Assets/Eternius/Models/Tripo/ ;; esac
done
python -I Tools/fix_tripo_glb.py Assets/Eternius/Models/Tripo/*.glb
unity command script eval 'UnityEditor.AssetDatabase.Refresh(UnityEditor.ImportAssetOptions.ForceSynchronousImport); return "ok";' --timeout 900
# glTFast imports clips for Mecanim by default; the game plays them as legacy clips
sed -i 's/animationMethod: 2/animationMethod: 1/' Assets/Eternius/Models/Tripo/*_anim.glb.meta
unity command script eval 'UnityEditor.AssetDatabase.Refresh(UnityEditor.ImportAssetOptions.ForceSynchronousImport); UnityEditor.EditorApplication.ExecuteMenuItem("Eternius/Rebuild Asset Catalog"); UnityEditor.AssetDatabase.SaveAssets(); return "ok";' --timeout 900
