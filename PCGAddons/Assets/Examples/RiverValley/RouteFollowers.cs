using UnityEngine;

namespace PCG.Geometry.Examples
{
	public sealed class RouteFollowers : MonoBehaviour
	{
		[HideInInspector]
		public TravelPath[] Paths;
		[HideInInspector]
		public TravelItem[] Items;
		public float Speed;
		public float Stride;

		private double _startTime;
		private Mesh[] _walking;
		private Vector3[] _rest;
		private Vector3[] _pose;

		private void Start()
		{
			_startTime = Time.timeAsDouble;
			if (Stride <= 0 || Items.Length == 0)
			{
				return;
			}
			_walking = new Mesh[Mathf.Min(4, Items.Length)];
			int phase = 0;
			foreach (var item in Items)
			{
				if (!item.Target)
				{
					continue;
				}
				var filter = item.Filter;
				if (!_walking[phase])
				{
					var copy = Instantiate(filter.sharedMesh);
					copy.MarkDynamic();
					_walking[phase] = copy;
					if (phase == 0)
					{
						_rest = copy.vertices;
						_pose = new Vector3[_rest.Length];
					}
				}
				filter.sharedMesh = _walking[phase];
				phase = (phase + 1) % _walking.Length;
			}
		}

		private void OnDestroy()
		{
			if (_walking == null)
			{
				return;
			}
			foreach (var copy in _walking)
			{
				if (copy)
				{
					Destroy(copy);
				}
			}
		}

		private void Update()
		{
			Sample((float)(Time.timeAsDouble - _startTime));
		}

		public void Sample(float seconds)
		{
			float distance = seconds * Speed;
			for (int n = 0; _walking != null && n < _walking.Length; n++)
			{
				if (!_walking[n])
				{
					continue;
				}
				float phase = distance * Mathf.PI / Stride + n * 2 * Mathf.PI / _walking.Length;
				float swing = Mathf.Sin(phase);
				float lift = Mathf.Cos(phase);
				for (int i = 0; i < _pose.Length; i++)
				{
					var p = _rest[i];
					float side = Mathf.Sign(p.x);
					float leg = Mathf.Clamp01((.86f - p.y) / .78f);
					float arm = Mathf.InverseLerp(.18f, .27f, Mathf.Abs(p.x)) * Mathf.Clamp01((1.41f - p.y) / .55f);
					p.z += side * swing * (.31f * leg - .15f * arm);
					p.y += Mathf.Max(0, lift * side) * leg * .11f + .025f * swing * swing * (1 - leg);
					_pose[i] = p;
				}
				_walking[n].vertices = _pose;
			}
			foreach (var item in Items)
			{
				if (!item.Target)
				{
					continue;
				}
				var route = Paths[item.Path];
				float shift = item.Period > 0 ? distance * route.Length / (9f * item.Period) : distance;
				route.Evaluate(item.Start + shift, out var p, out var q);
				item.Target.SetLocalPositionAndRotation(p, q);
			}
		}
	}
}
