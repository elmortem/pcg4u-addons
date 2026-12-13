using UnityEngine;

namespace PCG.Geometry.Examples
{
	[DisallowMultipleComponent]
	public sealed class CrossingHead : MonoBehaviour
	{
		public GameObject Red;
		public GameObject Amber;
		public GameObject Green;
		public GameObject Wait;
		public GameObject Walk;
		public GameObject Request;

		public void Show(CrossingPhase phase, bool requested)
		{
			Switch(Red, phase != CrossingPhase.Vehicles && phase != CrossingPhase.Amber);
			Switch(Amber, phase == CrossingPhase.Amber);
			Switch(Green, phase == CrossingPhase.Vehicles);
			Switch(Walk, phase == CrossingPhase.Walk);
			Switch(Wait, phase != CrossingPhase.Walk);
			Switch(Request, requested && phase != CrossingPhase.Walk);
		}

		private static void Switch(GameObject lamp, bool visible)
		{
			if (lamp && lamp.activeSelf != visible)
			{
				lamp.SetActive(visible);
			}
		}
	}
}
