using UnityEngine;

public static class GameSettings
{
	public static float ParticleQuality
	{
		get
		{
			return PlayerPrefs.GetFloat("particleQuality", 1f);
		}
		set
		{
			PlayerPrefs.SetFloat("particleQuality", Mathf.Clamp01(value));
			PlayerPrefs.Save();
		}
	}

	public static float ShadowQuality
	{
		get
		{
			return PlayerPrefs.GetFloat("shadowQuality", 1f);
		}
		set
		{
			PlayerPrefs.SetFloat("shadowQuality", Mathf.Clamp01(value));
			PlayerPrefs.Save();
		}
	}
}
