/*
 * ii Reborn
 * Portions Copyright (C) 2025–2026 Goldentrophy Software
 * Licensed under GNU GPL v3.0-or-later — see LICENSE and NOTICE.
 * This file is part of a derivative work; see NOTICE for attribution
 * and modification history. Do not remove this notice.
 */

using System.Collections.Generic;
using iiMenu.Managers;
using UnityEngine;
using static iiMenu.Menu.Main;

namespace iiMenu.Classes.Menu
{
    public class KeyboardKey : MonoBehaviour
	{
		public static readonly Dictionary<string, KeyboardKey> keyLookupDictionary = new Dictionary<string, KeyboardKey>();
		public string key;
		public static float delay;
		private Vector3 baseScale;
		private bool hasBaseScale;
		private float animTimer;

		public void Start()
		{
			keyLookupDictionary[gameObject.name] = this;
			baseScale = transform.localScale;
			hasBaseScale = true;
		}

		public void Update()
		{
			if (!hasBaseScale || animTimer <= 0f) return;
			animTimer = Mathf.Max(0f, animTimer - Time.deltaTime);
			float s = 1f - Mathf.Sin(animTimer / 0.12f * Mathf.PI) * 0.18f;
			transform.localScale = baseScale * s;
		}

		public void OnTriggerEnter(Collider collider)
		{
			if ((collider != lKeyCollider && collider != rKeyCollider) || menu == null || !(Time.time > delay)) return;
			if (!iiMenu.Menu.Buttons.GetIndex("Disable Keyboard Delay").enabled)
				delay = Time.time + 0.1f;

			float haptic = KeyboardSettings.CurrentHaptic;
			if (doButtonsVibrate && haptic > 0f)
				GorillaTagger.Instance.StartVibration(collider == lKeyCollider, GorillaTagger.Instance.tagHapticStrength / 2f * haptic, GorillaTagger.Instance.tagHapticDuration / 2f);

			int soundId = KeyboardSettings.CurrentSoundId;
			if (soundId >= 0)
				VRRig.LocalRig.PlayHandTapLocal(soundId, collider == lKeyCollider, buttonClickVolume / 10f);

			if (KeyboardSettings.KeyAnimation && hasBaseScale)
				animTimer = 0.12f;

			PressKeyboardKey(key);
		}
	}
}
