using System;
using UnityEngine;
using UnityEngine.EventSystems;

public class UIHoverEvents : MonoBehaviour, IPointerEnterHandler, IEventSystemHandler, IPointerExitHandler
{
	public Action onEnter;

	public Action onExit;

	public void OnPointerEnter(PointerEventData eventData)
	{
		onEnter?.Invoke();
	}

	public void OnPointerExit(PointerEventData eventData)
	{
		onExit?.Invoke();
	}
}
