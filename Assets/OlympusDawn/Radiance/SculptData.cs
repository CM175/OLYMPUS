using System;
using System.IO;
using System.IO.Compression;

namespace OlympusDawn
{
    /// <summary>Reads the compact, little-endian RAD1 character meshes without depending on Unity.</summary>
    internal sealed class SculptData
    {
        internal struct Vertex
        {
            internal short x,y,z;
            internal sbyte nx,ny,nz;
            internal byte r,g,b,finish;
        }
        internal readonly float x,y,z;
        internal readonly Vertex[] vertices;
        internal readonly int[] triangles;

        SculptData(BinaryReader r)
        {
            x=r.ReadSingle(); y=r.ReadSingle(); z=r.ReadSingle();
            int count=r.ReadInt32(), indices=r.ReadInt32();
            if(count<3 || count>65535 || indices<3 || indices>393216 || indices%3!=0)
                throw new InvalidDataException("Invalid character topology");
            vertices=new Vertex[count];
            for(int i=0;i<count;i++)
                vertices[i]=new Vertex {
                    x=r.ReadInt16(), y=r.ReadInt16(), z=r.ReadInt16(),
                    nx=r.ReadSByte(), ny=r.ReadSByte(), nz=r.ReadSByte(),
                    r=r.ReadByte(), g=r.ReadByte(), b=r.ReadByte(), finish=r.ReadByte()
                };
            triangles=new int[indices];
            for(int i=0;i<indices;i++)
            {
                int index=r.ReadUInt16();
                if(index>=count) throw new InvalidDataException("Index outside character mesh");
                triangles[i]=index;
            }
        }

        internal static SculptData[] Decode(byte[] data)
        {
            using var stream=new MemoryStream(data,false);
            using var gzip=new GZipStream(stream,CompressionMode.Decompress);
            using var r=new BinaryReader(new BufferedStream(gzip));
            if(r.ReadUInt32()!=0x31444152u) throw new InvalidDataException("Expected RAD1");
            int count=r.ReadByte();
            if(count!=1 && count!=5) throw new InvalidDataException("Unknown character rig");
            var parts=new SculptData[count];
            for(int i=0;i<count;i++) parts[i]=new SculptData(r);
            if(r.BaseStream.ReadByte()!=-1) throw new InvalidDataException("Unexpected mesh data");
            return parts;
        }
    }
}
