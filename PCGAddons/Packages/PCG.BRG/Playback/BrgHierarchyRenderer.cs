using System;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;

namespace BRG
{
	[DisallowMultipleComponent]
	public sealed class BrgHierarchyRenderer : MonoBehaviour
	{
		private const int HeaderBytes = 96;
		private const int ItemBytes = 112;
		public BrgPart[] Parts;
		public BrgPlacement[] Items;
		public Bounds BlockBounds;

		private GraphicsBuffer[] _buffers;
		private BatchRendererGroup _group;
		private BatchID[] _batches;
		private BatchMeshID[] _meshes;
		private BatchMaterialID[] _materials;
		private bool[] _flips;
		private float _bias;
		public static int LiveBuffers { get; private set; }

		public static int Capacity()
		{
			if (!SystemInfo.supportsInstancing)
			{
				throw new NotSupportedException("BRG hierarchy playback requires GPU instancing.");
			}
			switch (BatchRendererGroup.BufferTarget)
			{
				case BatchBufferTarget.RawBuffer:
					return (int)Math.Min(65000L, (SystemInfo.maxGraphicsBufferSize - HeaderBytes) / ItemBytes);
				case BatchBufferTarget.ConstantBuffer:
					return Math.Min(65000, (BatchRendererGroup.GetConstantBufferMaxWindowSize() - HeaderBytes) / ItemBytes);
				default:
					throw new NotSupportedException($"BRG cannot use the graphics buffer type on {SystemInfo.graphicsDeviceType}.");
			}
		}

		private void OnEnable()
		{
			if (Items == null || Items.Length == 0 || Parts == null || Parts.Length == 0)
			{
				return;
			}
			int cap = Capacity();
			if (Items.Length > cap)
			{
				throw new NotSupportedException($"BRG block contains {Items.Length} items. This backend supports {cap}. Generate with a smaller Max Items value.");
			}
			try
			{
				_bias = QualitySettings.lodBias;
				_buffers = new GraphicsBuffer[Parts.Length];
				_batches = new BatchID[Parts.Length];
				_meshes = new BatchMeshID[Parts.Length];
				_materials = new BatchMaterialID[Parts.Length];
				_flips = new bool[checked(Parts.Length * Items.Length)];
				_group = new BatchRendererGroup(Cull, IntPtr.Zero);
				_group.SetGlobalBounds(BlockBounds);
				for (int i = 0; i < Parts.Length; i++)
				{
					Register(i);
				}
			}
			catch
			{
				Dispose();
				throw;
			}
		}

		private void OnDisable() => Dispose();
		private void OnDestroy() => Dispose();

		private void Dispose()
		{
			_group?.Dispose();
			_group = null;
			if (_buffers == null)
			{
				return;
			}
			foreach (var buffer in _buffers)
			{
				if (buffer != null)
				{
					buffer.Dispose();
					LiveBuffers--;
				}
			}
			_buffers = null;
			_flips = null;
			_batches = null;
			_meshes = null;
			_materials = null;
		}

		private static void Pack(float[] data, int offset, Matrix4x4 matrix)
		{
			for (int col = 0; col < 4; col++)
			{
				for (int row = 0; row < 3; row++)
				{
					data[offset++] = matrix[row, col];
				}
			}
		}

		private void Register(int index)
		{
			var part = Parts[index];
			if (part?.Mesh == null || part.Submesh < 0 || part.Submesh >= part.Mesh.subMeshCount ||
				part.Material == null || part.Material.shader == null || !part.Material.shader.isSupported)
			{
				throw new InvalidOperationException($"BRG part {index} has an invalid mesh, submesh or shader.");
			}
			string colorName = part.Material.HasProperty("_BaseColor") ? "_BaseColor" : "_UnlitColor";
			if (!part.Material.HasProperty(colorName))
			{
				throw new InvalidOperationException($"BRG part {index} has no supported instance color.");
			}
			_meshes[index] = _group.RegisterMesh(part.Mesh);
			_materials[index] = _group.RegisterMaterial(part.Material);
			int count = Items.Length;
			bool constant = BatchRendererGroup.BufferTarget == BatchBufferTarget.ConstantBuffer;
			int bytes = HeaderBytes + count * ItemBytes;
			int window = constant ? BatchRendererGroup.GetConstantBufferMaxWindowSize() : 0;
			int stride = constant ? 16 : 4;
			var buffer = new GraphicsBuffer(constant ? GraphicsBuffer.Target.Constant : GraphicsBuffer.Target.Raw,
				(constant ? window : bytes) / stride, stride);
			_buffers[index] = buffer;
			LiveBuffers++;
			int start = HeaderBytes / sizeof(float);
			int inverse = start + count * 12;
			int color = inverse + count * 12;
			var data = new float[bytes / sizeof(float)];
			Color tint = part.Material.GetColor(colorName);
			for (int i = 0; i < count; i++)
			{
				var matrix = Items[i].Matrix * part.LocalMatrix;
				_flips[index * count + i] = matrix.determinant < 0;
				Pack(data, start + 12 * i, matrix);
				Pack(data, inverse + 12 * i, matrix.inverse);
				var c = (Color)Items[i].Color * tint;
				for (int channel = 0; channel < 4; channel++)
				{
					data[color + i * 4 + channel] = c[channel];
				}
			}
			buffer.SetData(data);
			var metadata = new NativeArray<MetadataValue>(3, Allocator.Temp);
			metadata[0] = Property("unity_ObjectToWorld", start);
			metadata[1] = Property("unity_WorldToObject", inverse);
			metadata[2] = Property(colorName, color);
			try
			{
				_batches[index] = _group.AddBatch(metadata, buffer.bufferHandle, 0, (uint)window);
			}
			finally
			{
				metadata.Dispose();
			}
		}

		private static MetadataValue Property(string name, int offset)
		{
			return new MetadataValue { NameID = Shader.PropertyToID(name), Value = 0x80000000u | checked((uint)offset * sizeof(float)) };
		}

		public static bool Visible(BrgPart part, BrgPlacement item, LODParameters view, bool shadow, float bias)
		{
			if (shadow ? part.Shadows == ShadowCastingMode.Off : part.Shadows == ShadowCastingMode.ShadowsOnly)
			{
				return false;
			}
			float halfHeight = view.isOrthographic ? view.orthoSize :
				Vector3.Distance(view.cameraPosition, item.Center) * Mathf.Tan(view.fieldOfView * (Mathf.Deg2Rad * 0.5f));
			float height = item.Height * bias / Mathf.Max(2 * halfHeight, 1e-6f);
			return height >= part.MinHeight && height < part.MaxHeight;
		}

		public static bool Intersects(Bounds bounds, NativeArray<Plane> planes, int first, int count)
		{
			var extent = bounds.extents;
			for (int i = first; i < first + count; i++)
			{
				var plane = planes[i];
				var n = plane.normal;
				float radius = Mathf.Abs(n.x) * extent.x + Mathf.Abs(n.y) * extent.y + Mathf.Abs(n.z) * extent.z;
				if (plane.GetDistanceToPoint(bounds.center) < -radius)
				{
					return false;
				}
			}
			return true;
		}

		public static ushort Visibility(Bounds bounds, BatchCullingContext view)
		{
			if (view.cullingSplits.Length == 0)
			{
				return Intersects(bounds, view.cullingPlanes, 0, view.cullingPlanes.Length) ? (ushort)1 : (ushort)0;
			}
			ushort mask = 0;
			for (int i = 0; i < Math.Min(view.cullingSplits.Length, 16); i++)
			{
				var split = view.cullingSplits[i];
				if (Intersects(bounds, view.cullingPlanes, split.cullingPlaneOffset, split.cullingPlaneCount))
				{
					mask |= (ushort)(1 << i);
				}
			}
			return mask;
		}

		private static unsafe T* Allocate<T>(int count) where T : unmanaged
		{
			return (T*)UnsafeUtility.Malloc((long)count * sizeof(T), UnsafeUtility.AlignOf<long>(), Allocator.TempJob);
		}

		private unsafe JobHandle Cull(BatchRendererGroup group, BatchCullingContext view, BatchCullingOutput output, IntPtr userContext)
		{
			var draws = (BatchCullingOutputDrawCommands*)output.drawCommands.GetUnsafePtr();
			*draws = default;
			if (view.viewType != BatchCullingViewType.Camera && view.viewType != BatchCullingViewType.Light ||
				Visibility(BlockBounds, view) == 0)
			{
				return default;
			}
			int count = Items.Length;
			bool light = view.viewType == BatchCullingViewType.Light;
			int capacity = Parts.Length * 2;
			draws->drawCommands = Allocate<BatchDrawCommand>(capacity);
			draws->drawRanges = Allocate<BatchDrawRange>(capacity);
			draws->visibleInstances = Allocate<int>(checked(Parts.Length * count));
			var visibility = new NativeArray<ushort>(count, Allocator.Temp);
			for (int i = 0; i < count; i++)
			{
				visibility[i] = Visibility(Items[i].Bounds, view);
			}
			for (int partIndex = 0; partIndex < Parts.Length; partIndex++)
			{
				var part = Parts[partIndex];
				if ((view.cullingLayerMask & (1u << part.Layer)) == 0)
				{
					continue;
				}
				int begin = draws->drawCommandCount;
				for (int flip = 0; flip < 2; flip++)
				{
					int first = draws->visibleInstanceCount;
					ushort splits = 0;
					for (int row = 0; row < count; row++)
					{
						if (visibility[row] == 0 || _flips[partIndex * count + row] != (flip != 0) ||
							!Visible(part, Items[row], view.lodParameters, light, _bias))
						{
							continue;
						}
						splits |= visibility[row];
						draws->visibleInstances[draws->visibleInstanceCount++] = row;
					}
					if (first == draws->visibleInstanceCount)
					{
						continue;
					}
					draws->drawCommands[draws->drawCommandCount++] = new BatchDrawCommand
					{
						visibleOffset = (uint)first,
						visibleCount = (uint)(draws->visibleInstanceCount - first),
						batchID = _batches[partIndex],
						meshID = _meshes[partIndex],
						materialID = _materials[partIndex],
						submeshIndex = (ushort)part.Submesh,
						splitVisibilityMask = splits,
						flags = flip == 0 ? 0 : BatchDrawCommandFlags.FlipWinding
					};
				}
				if (begin != draws->drawCommandCount)
				{
					draws->drawRanges[draws->drawRangeCount++] = new BatchDrawRange
					{
						drawCommandsBegin = (uint)begin,
						drawCommandsCount = (uint)(draws->drawCommandCount - begin),
						filterSettings = new BatchFilterSettings
						{
							layer = (byte)part.Layer,
							renderingLayerMask = part.RenderingLayers,
							shadowCastingMode = part.Shadows,
							receiveShadows = part.ReceiveShadows,
							motionMode = MotionVectorGenerationMode.Camera
						}
					};
				}
			}
			visibility.Dispose();
			return default;
		}
	}
}
