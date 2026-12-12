using System;
using System.IO;
using System.Runtime.InteropServices;
using PCG.Cache;
using PCG.Cache.Serializers;
using PCG.Sweep;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace PCG.Geometry
{
	public sealed class GeometrySerializer : IPcgCacheSerializer
	{
		public int TypeId => 0x47454F31;
		public bool RequiresMainThread => false;

		[InitializeOnLoadMethod]
		private static void Initialize()
		{
			PcgCacheSerializerRegistry.Register(new GeometrySerializer());
		}

		public bool CanHandle(Type type)
		{
			return type == typeof(GeometryMesh) || type == typeof(GeometrySection) || type == typeof(SweepProfile);
		}

		public void Write(BinaryWriter writer, object value)
		{
			switch (value)
			{
				case GeometryMesh mesh:
					WriteArray(writer, mesh.Vertices);
					WriteArray(writer, mesh.Uvs);
					WriteArray(writer, mesh.Triangles);
					PcgAttributeSetCacheIO.Write(writer, mesh.Attributes);
					break;
				case GeometrySection section:
					writer.Write(section.Station);
					writer.Write(section.Closed);
					WriteArray(writer, section.Points);
					PcgAttributeSetCacheIO.Write(writer, section.Attributes);
					break;
				case SweepProfile profile:
					writer.Write(profile.Closed);
					WriteArray(writer, profile.Points);
					WriteArray(writer, profile.Segments);
					WriteArray(writer, profile.Us);
					break;
				default:
					throw new InvalidDataException("Unsupported geometry value.");
			}
		}

		public object Read(BinaryReader reader, Type type)
		{
			if (type == typeof(GeometryMesh))
			{
				var mesh = new GeometryMesh
				{
					Vertices = ReadArray<Vector3>(reader, GeometryWork.MaxVertices),
					Uvs = ReadArray<Vector2>(reader, GeometryWork.MaxVertices),
					Triangles = ReadArray<int>(reader, GeometryWork.MaxTriangles * 3)
				};
				mesh.Attributes.Append(PcgAttributeSetCacheIO.Read(reader));
				if (mesh.Vertices.Length != mesh.Uvs.Length || mesh.Triangles.Length % 3 != 0 || mesh.Attributes.Count != mesh.Count)
				{
					throw new InvalidDataException("Mesh channel lengths do not match.");
				}
				foreach (int index in mesh.Triangles)
				{
					if ((uint)index >= mesh.Vertices.Length)
					{
						throw new InvalidDataException("A mesh index is out of range.");
					}
				}
				return mesh;
			}
			if (type == typeof(GeometrySection))
			{
				var section = new GeometrySection
				{
					Station = reader.ReadSingle(),
					Closed = reader.ReadBoolean(),
					Points = ReadArray<Vector2>(reader, GeometryWork.MaxProfilePoints)
				};
				section.Attributes.Append(PcgAttributeSetCacheIO.Read(reader));
				if (section.Attributes.Count != section.Count)
				{
					throw new InvalidDataException("Section channel lengths do not match.");
				}
				return section;
			}
			if (type == typeof(SweepProfile))
			{
				var profile = new SweepProfile
				{
					Closed = reader.ReadBoolean(),
					Points = ReadArray<float2>(reader, GeometryWork.MaxVertices),
					Segments = ReadArray<int>(reader, GeometryWork.MaxVertices * 2),
					Us = ReadArray<float>(reader, GeometryWork.MaxVertices)
				};
				if (profile.Points.Length != profile.Us.Length || profile.Segments.Length % 2 != 0)
				{
					throw new InvalidDataException("Profile channel lengths do not match.");
				}
				foreach (int index in profile.Segments)
				{
					if ((uint)index >= profile.Points.Length)
					{
						throw new InvalidDataException("A profile index is out of range.");
					}
				}
				return profile;
			}
			throw new InvalidDataException("Unsupported geometry type.");
		}

		private static void WriteArray<T>(BinaryWriter writer, T[] data) where T : unmanaged
		{
			writer.Write(data.Length);
			var bytes = MemoryMarshal.AsBytes(data.AsSpan());
			var buffer = new byte[Math.Min(65536, bytes.Length)];
			while (bytes.Length > 0)
			{
				int n = Math.Min(buffer.Length, bytes.Length);
				bytes.Slice(0, n).CopyTo(buffer);
				writer.Write(buffer, 0, n);
				bytes = bytes.Slice(n);
			}
		}

		private static T[] ReadArray<T>(BinaryReader reader, int maximum) where T : unmanaged
		{
			int count = reader.ReadInt32();
			if (count < 0 || count > maximum)
			{
				throw new InvalidDataException("Invalid geometry buffer size.");
			}
			var data = new T[count];
			var bytes = MemoryMarshal.AsBytes(data.AsSpan());
			var buffer = new byte[Math.Min(65536, bytes.Length)];
			while (bytes.Length > 0)
			{
				int n = reader.Read(buffer, 0, Math.Min(buffer.Length, bytes.Length));
				if (n == 0)
				{
					throw new EndOfStreamException();
				}
				buffer.AsSpan(0, n).CopyTo(bytes);
				bytes = bytes.Slice(n);
			}
			return data;
		}
	}
}
