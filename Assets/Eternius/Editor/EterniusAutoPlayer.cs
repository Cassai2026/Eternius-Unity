using System.Collections.Generic;
using System.IO;
using Eternius.Gameplay;
using Eternius.World;
using UnityEditor;
using UnityEngine;

/// <summary>
/// A test player that plays the open level the way a person would: it takes a moment to react, keeps its
/// distance, circles, dashes out of casts, uses every power and potion, gathers lights, opens chests,
/// takes portals, and writes down what went wrong. Start a level, then Eternius > Test Player > Play.
/// </summary>
public static class EterniusAutoPlayer
{
    private const string ReportPath = "Reports/playtest.txt";
    private static float _next, _began, _lastHp, _taken, _lowest, _stuckSince, _side = 1f, _sideUntil;
    private static Vector3 _lastAt;
    private static int _healthUsed, _manaUsed, _errors, _stage;
    private static readonly List<string> Notes = new List<string>();
    private static bool _running;

    public static string Result { get; private set; } = "";
    public static string Log => string.Join(" / ", Notes);

    [MenuItem("Eternius/Test Player/Play")]
    public static string Play()
    {
        if (!EditorApplication.isPlaying) return "start the level first";
        Stop();
        _running = true;
        _began = Time.time; _next = 0f; _lastHp = -1f; _taken = 0f; _lowest = 1f; _stuckSince = Time.time;
        _healthUsed = _manaUsed = _errors = 0; _stage = -1; Result = "playing"; Notes.Clear();
        EditorApplication.update += Step;
        Application.logMessageReceived += OnLog;
        return "test player on";
    }

    [MenuItem("Eternius/Test Player/Stop")]
    public static void Stop()
    {
        if (!_running) return;
        _running = false;
        EditorApplication.update -= Step;
        Application.logMessageReceived -= OnLog;
    }

    private static void OnLog(string message, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception) return;
        if (_errors++ < 5) Notes.Add("game error: " + message);
    }

    private static void Step()
    {
        if (!EditorApplication.isPlaying) { Finish("stopped"); return; }
        if (Time.time < _next) return;
        _next = Time.time + Random.Range(0.16f, 0.3f); // about as quick as a person

        var game = EterniusGameLoop.Instance;
        var hero = EterniusHeroController.Instance;
        var stages = EterniusStageManager.Instance;
        if (game == null || hero == null || stages == null) return;
        if (game.State != RunState.Running) { Finish(game.State.ToString()); return; }
        if (Time.time - _began > 700f) { Finish("gave up after 12 minutes"); return; }

        if (stages.CurrentStageIndex != _stage)
        {
            _stage = stages.CurrentStageIndex;
            Notes.Add($"{Time.time - _began,4:F0}s  stage {_stage + 1}: {stages.CurrentStageName}");
        }
        if (_lastHp >= 0f && game.Hp < _lastHp) _taken += _lastHp - game.Hp;
        _lastHp = game.Hp;
        float health = game.Hp / Mathf.Max(1f, game.MaxHp);
        _lowest = Mathf.Min(_lowest, health);

        var potions = Object.FindAnyObjectByType<EterniusLootAndPotions>();
        if (potions != null && health < 0.4f) { float before = game.Hp; potions.UseHealthPotion(); if (game.Hp > before) _healthUsed++; }
        if (potions != null && game.Mana < game.MaxMana * 0.25f) { float before = game.Mana; potions.UseManaPotion(); if (game.Mana > before) _manaUsed++; }
        if (health < 0.6f) hero.CastMend();

        Vector3 here = hero.transform.position;
        EterniusCombatTarget foe = null;
        float best = 250f;
        int close = 0;
        foreach (var t in EterniusCombatTarget.ActiveTargets)
        {
            if (t == null || !t.IsAlive || t.GetComponent<EterniusHeroController>() != null) continue;
            float d = Vector3.Distance(t.transform.position, here);
            if (d < 7f) close++;
            if (d < best) { best = d; foe = t; }
        }

        if (foe != null && best < 18f) Fight(hero, foe, best, close, health);
        if (foe == null || best > 9f || stages.PendingDoor != null) Explore(hero, here, foe);
        WatchStuck(hero, here, foe, best);
    }

    private static void Fight(EterniusHeroController hero, EterniusCombatTarget foe, float distance, int close, float health)
    {
        Vector3 to = foe.transform.position - hero.transform.position;
        to.y = 0f;
        if (to.sqrMagnitude < 0.01f) to = hero.transform.forward;
        Vector3 away = -to.normalized;

        if (foe.IsCasting)
        {
            if (hero.InterruptCd <= 0f) hero.CastInterrupt();
            else if (distance < 9f) hero.Dash(Vector3.Cross(Vector3.up, away) * _side); // get out of the way
        }

        if (Time.time > _sideUntil) { _side = Random.value < 0.5f ? -1f : 1f; _sideUntil = Time.time + Random.Range(1.5f, 3f); }
        if (distance > 10f) hero.MoveToWorldPoint(foe.transform.position);
        else
        {
            // back off from anything close, otherwise circle it
            bool sword = hero.ActiveHeroData?.attackKind == "melee"; // a sword has to stay close
            Vector3 step = sword && distance > 2.8f ? -away * (distance - 2f) : distance < (sword ? 1.8f : 4f) ? away * 4f : Vector3.Cross(Vector3.up, away) * (_side * 3f);
            hero.MoveToWorldPoint(hero.transform.position + step);
        }

        hero.transform.rotation = Quaternion.LookRotation(to.normalized);
        hero.CastPrimary();
        hero.CastStrike(foe);
        if (close >= 3) hero.CastFrost();
        if (close >= 2 || distance < 6f) hero.CastSlot(0);
        hero.CastSlot(1);
        if (health < 0.75f || close >= 3) hero.CastSlot(2);
        hero.CastChain();
        if (foe.IsBoss || close >= 2 || foe.Hp > 150f) hero.CastMeteor();
        if (foe.IsBoss || close >= 4) hero.CastTransform();
    }

    private static void Explore(EterniusHeroController hero, Vector3 here, EterniusCombatTarget foe)
    {
        foreach (var beacon in Object.FindObjectsByType<EterniusLightBeacon>())
            if (beacon.isActiveAndEnabled && Vector3.Distance(beacon.transform.position, here) < (foe == null ? 250f : 30f)) { hero.MoveToWorldPoint(beacon.transform.position); return; }

        if (here.x > 1500f && foe == null) // in a hidden room: take the way back out
            foreach (var way in Object.FindObjectsByType<EterniusTilePortal>())
                if (way.WayOut) { hero.MoveToWorldPoint(way.transform.position); return; }

        var gate = EterniusStageManager.Instance.PendingDoor;
        if (gate != null) { hero.MoveToWorldPoint(gate.position); return; }

        if (foe != null && foe.IsBoss) { hero.MoveToWorldPoint(foe.transform.position); return; }

        var ring = GameObject.Find("HoldRing"); // the "hold the ring" circle
        if (ring != null && Vector3.Distance(ring.transform.position, here) < 400f)
        {
            if (Vector3.Distance(ring.transform.position, here) > 3f) hero.MoveToWorldPoint(ring.transform.position);
            return;
        }
        if (foe != null) { hero.MoveToWorldPoint(foe.transform.position); return; }

        foreach (var chest in Object.FindObjectsByType<EterniusChestInteractable>())
            if (!chest.Opened && Vector3.Distance(chest.transform.position, here) < 25f) { hero.MoveToWorldPoint(chest.transform.position); return; }

        Transform door = null;
        float near = 60f;
        foreach (var portal in Object.FindObjectsByType<EterniusTilePortal>())
        {
            var swirl = portal.transform.Find("Swirl");
            float d = Vector3.Distance(portal.transform.position, here);
            if (swirl != null && swirl.gameObject.activeSelf && d < near && portal.transform.position.z > here.z) { near = d; door = portal.transform; }
        }
        if (door != null) hero.MoveToWorldPoint(door.position);
    }

    private static Vector3 _stuckAt;
    private static float _firstStuck;

    private static void WatchStuck(EterniusHeroController hero, Vector3 here, EterniusCombatTarget foe, float distance)
    {
        bool fighting = foe != null && distance < 12f;
        if (fighting || (here - _lastAt).sqrMagnitude > 1f) { _lastAt = here; _stuckSince = Time.time; return; }
        if (Time.time - _stuckSince < 8f) return;
        if ((here - _stuckAt).sqrMagnitude > 25f) { _stuckAt = here; _firstStuck = Time.time; }
        string after = foe != null ? foe.name + " " + foe.transform.position.ToString("F0") : "no enemy";
        foreach (var b in Object.FindObjectsByType<EterniusLightBeacon>()) if (b.isActiveAndEnabled) after += ", light " + b.transform.position.ToString("F0");
        foreach (var w in Object.FindObjectsByType<EterniusDarkWell>()) after += ", well " + w.transform.position.ToString("F0");
        Notes.Add($"{Time.time - _began,4:F0}s  stuck at {here.x:F0}, {here.y:F0}, {here.z:F0} (stage {_stage + 1}) after {after}");
        if (Time.time - _firstStuck > 60f) { Finish("STUCK for a minute"); return; }
        hero.Dash(Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward);
        _stuckSince = Time.time;
    }

    private static void Finish(string how)
    {
        Stop();
        var game = EterniusGameLoop.Instance;
        string level = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if (EterniusStageManager.Instance != null) level = $"level {Eternius.Core.EterniusSessionConfig.ActiveLevelIndex + 1}";
        Result = $"{level}: {how} in {Time.time - _began:F0}s, took {_taken:F0} damage, lowest health {_lowest * 100f:F0}%, "
               + $"potions {_healthUsed} health {_manaUsed} mana, errors {_errors}" + (game != null ? $", hero level {game.Level}" : "");
        Directory.CreateDirectory("Reports");
        File.AppendAllText(ReportPath, System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "  " + Result + "\n  " + string.Join("\n  ", Notes) + "\n");
        Debug.Log("[test player] " + Result);
    }
}
