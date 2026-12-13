using System.Collections.Generic;
using UnityEngine;

public static class UIState
{
	private static readonly HashSet<Object> openMenus = new HashSet<Object>();

	public static bool MenuOpen => openMenus.Count > 0;

	public static void SetOpen(Object owner, bool isOpen)
	{
		if (!(owner == null))
		{
			if (isOpen)
			{
				openMenus.Add(owner);
			}
			else
			{
				openMenus.Remove(owner);
			}
		}
	}

	public static string OpenList()
	{
		string text = "";
		foreach (Object openMenu in openMenus)
		{
			text = text + ((openMenu != null) ? openMenu.GetType().Name : "null") + " ";
		}
		if (text.Length <= 0)
		{
			return "(boş)";
		}
		return text;
	}

	public static bool AnyOpenExcept(Object a, Object b)
	{
		foreach (Object openMenu in openMenus)
		{
			if (!(openMenu == null) && !(openMenu == a) && !(openMenu == b))
			{
				return true;
			}
		}
		return false;
	}
}
