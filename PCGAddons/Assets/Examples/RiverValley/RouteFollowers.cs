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

		[HideInInspector]
		public SharedGroupMaker Owner;
		[HideInInspector]
		public Mesh Rest;
		[HideInInspector]
		public Mesh[] PreviewPoses;
		[HideInInspector]
		public float BodyScale;
		[HideInInspector]
		public float CurbHeight;
		[HideInInspector]
		public Vector3 WheelPivot;
		[HideInInspector]
		public int[] WheelSections;
		[HideInInspector]
		public Material[] WheelMaterials;

		internal float[] Progress;
		internal float[] Velocity;
		internal float[] Limit;
		internal PedestrianCrossing[][] Crossings;
		private StreetMovement _network;
		private WalkingPose _gait;
		private const int PoseCount = 28;
		private WheelAnimation _wheels;
		private Mesh _source;
		private double _startTime;
		private Mesh[] _walking;
		private Vector3[] _rest;
		private Vector3[] _pose;

		private void Start()
		{
			_startTime = Time.timeAsDouble;
			Progress = new float[Items.Length];
			Velocity = new float[Items.Length];
			Limit = new float[Items.Length];
			for (int i = 0; i < Items.Length; i++)
			{
				Velocity[i] = Cruise(Items[i]);
			}
			if (Owner && CurbHeight > 0)
			{
				_network = Owner.Movement;
				_network.Register(this);
			}
			if (Items.Length == 0)
			{
				return;
			}
			if (Stride <= 0)
			{
				if (WheelPivot.y > 0 && WheelSections != null && WheelSections.Length > 0)
				{
					_wheels = new WheelAnimation(Items[0].Filter.sharedMesh, WheelPivot, WheelSections, WheelMaterials, Mathf.Min(12, Items.Length));
				}
				return;
			}
			Crossings = new PedestrianCrossing[Paths.Length][];
			for (int i = 0; i < Paths.Length; i++)
			{
				Crossings[i] = PedestrianCrossing.Collect(Paths[i], CurbHeight);
			}
			if (BodyScale > 0)
			{
				_source = Rest ? Rest : Items[0].Filter.sharedMesh;
				_gait = new WalkingPose(_source, BodyScale, Stride);
				_walking = new Mesh[PoseCount];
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
					var copy = Instantiate(Rest ? Rest : filter.sharedMesh);
					copy.MarkDynamic();
					_walking[phase] = copy;
					if (phase == 0)
					{
						_source = Rest ? Rest : filter.sharedMesh;
						_rest = copy.vertices;
						_pose = new Vector3[_rest.Length];
					}
				}
				filter.sharedMesh = _walking[phase];
				phase = (phase + 1) % _walking.Length;
			}
		}

		private void OnEnable()
		{
			if (_network != null)
			{
				_network.Register(this);
			}
		}

		private void OnDisable()
		{
			if (_network != null)
			{
				_network.Remove(this);
			}
		}

		private void OnDestroy()
		{
			if (_wheels != null)
			{
				_wheels.Dispose();
			}
			if (_walking == null)
			{
				return;
			}
			foreach (var item in Items)
			{
				if (item.Filter)
				{
					item.Filter.sharedMesh = _source;
				}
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
			float seconds = (float)(Time.timeAsDouble - _startTime);
			if (_network != null)
			{
				_network.Tick();
				Pose(seconds, true);
			}
			else
			{
				Sample(seconds);
			}
		}

		private float Cruise(TravelItem item)
		{
			return item.Period > 0 ? Speed * Paths[item.Path].Length / (9f * item.Period) : Speed;
		}

		internal void Advance(float dt)
		{
			for (int i = 0; i < Items.Length; i++)
			{
				float speed = Cruise(Items[i]);
				float brake = Stride > 0 ? 3 : 5;
				float target = Mathf.Min(speed, Mathf.Sqrt(2 * brake * Limit[i]));
				float rate = target < Velocity[i] ? brake : Stride > 0 ? 2 : 2.7f;
				Velocity[i] = Mathf.MoveTowards(Velocity[i], target, rate * dt);
				float step = Velocity[i] * dt;
				if (step > Limit[i])
				{
					step = Limit[i];
					Velocity[i] = 0;
				}
				Limit[i] -= step;
				Progress[i] += step;
			}
		}

		public void Sample(float seconds)
		{
			Pose(seconds, false);
		}

		private Mesh StepPose(int index, float distance)
		{
			float cycles = distance / (2 * Stride) + index % 4 * .25f;
			int frame = Mathf.RoundToInt(Mathf.Repeat(cycles, 1) * PoseCount) % PoseCount;
			if (!_walking[frame])
			{
				var pose = Instantiate(_source);
				_gait.Apply(pose, frame * 2 * Mathf.PI / PoseCount);
				pose.UploadMeshData(true);
				_walking[frame] = pose;
			}
			return _walking[frame];
		}

		private void Pose(float seconds, bool simulated)
		{
			float distance = seconds * Speed;
			for (int n = 0; _gait == null && _walking != null && n < _walking.Length; n++)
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
			var camera = _wheels != null || _gait != null ? Camera.main : null;
			var view = camera ? transform.InverseTransformPoint(camera.transform.position) : Vector3.zero;
			if (_wheels != null)
			{
				_wheels.BeginFrame();
			}
			for (int i = 0; i < Items.Length; i++)
			{
				var item = Items[i];
				if (!item.Target)
				{
					continue;
				}
				var route = Paths[item.Path];
				float shift = simulated ? Progress[i] : seconds * Cruise(item);
				route.Evaluate(item.Start + shift, out var p, out var q);
				if (_walking != null && (simulated || _gait != null) && (!camera || (p - view).sqrMagnitude < 128 * 128))
				{
					var pose = simulated && Velocity[i] < .25f ? _source : _gait != null ? StepPose(i, shift) : _walking[i % _walking.Length];
					if (item.Filter.sharedMesh != pose)
					{
						item.Filter.sharedMesh = pose;
					}
				}
				item.Target.SetLocalPositionAndRotation(p, q);
				if (camera && _wheels != null)
				{
					if (!simulated)
					{
						Progress[i] = shift;
					}
					_wheels.Consider(i, (p - view).sqrMagnitude);
				}
			}
			if (_wheels != null)
			{
				_wheels.Pose(Items, Paths, Progress);
			}
		}
	}
}
