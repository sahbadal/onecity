using System.Collections.Generic;
using System.IO;
using System.Text;

namespace OneCity.Npc.Editor
{
    /// <summary>
    /// Reads which texture file belongs to which material straight from a binary FBX file.
    /// Unity finds them by name only, which fails for many Mixamo characters.
    /// </summary>
    internal sealed class FbxTextures
    {
        public const string Colour = "DiffuseColor";
        public const string Normal = "NormalMap";
        public const string Opacity = "TransparentColor";

        private const int FirstNode = 27;
        private const int LongHeaderVersion = 7500;

        private readonly byte[] _data;
        private readonly bool _hasLongHeader;
        private long _currentTexture;
        private readonly Dictionary<long, string> _materials = new Dictionary<long, string>();
        private readonly Dictionary<long, string> _textures = new Dictionary<long, string>();
        private readonly Dictionary<(string Material, string Slot), string> _files = new Dictionary<(string, string), string>();
        private readonly List<(long Child, long Parent, string Slot)> _links = new List<(long, long, string)>();

        private FbxTextures(byte[] data)
        {
            _data = data;
            _hasLongHeader = System.BitConverter.ToUInt32(data, 23) >= LongHeaderVersion;
            ReadNodes(FirstNode, data.Length, "");

            foreach ((long child, long parent, string slot) in _links)
            {
                if (_textures.TryGetValue(child, out string file) && _materials.TryGetValue(parent, out string material))
                    _files[(material, slot)] = file;
            }
        }

        /// <summary>Returns null for a text FBX or another kind of file.</summary>
        public static FbxTextures Read(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            bool isBinary = data.Length > FirstNode && Encoding.ASCII.GetString(data, 0, 18) == "Kaydara FBX Binary";
            return isBinary ? new FbxTextures(data) : null;
        }

        /// <summary>The file name without its folder, or null.</summary>
        public string Find(string material, string slot) => _files.TryGetValue((material, slot), out string file) ? file : null;

        private void ReadNodes(int position, int end, string parent)
        {
            while (position < end)
            {
                int start = position;
                long nodeEnd = ReadHeader(ref position, out int propertyCount);
                long propertyBytes = _hasLongHeader ? System.BitConverter.ToInt64(_data, start + 16) : System.BitConverter.ToUInt32(_data, start + 8);
                int nameLength = _data[position++];
                if (nodeEnd == 0)
                    return;

                string name = Encoding.ASCII.GetString(_data, position, nameLength);
                position += nameLength;
                int children = position + (int)propertyBytes;
                ReadNode(name, parent, position, propertyCount, children, (int)nodeEnd);
                position = (int)nodeEnd;
            }
        }

        private long ReadHeader(ref int position, out int propertyCount)
        {
            long nodeEnd;
            if (_hasLongHeader)
            {
                nodeEnd = System.BitConverter.ToInt64(_data, position);
                propertyCount = (int)System.BitConverter.ToInt64(_data, position + 8);
                position += 24;
            }
            else
            {
                nodeEnd = System.BitConverter.ToUInt32(_data, position);
                propertyCount = (int)System.BitConverter.ToUInt32(_data, position + 4);
                position += 12;
            }
            return nodeEnd;
        }

        private void ReadNode(string name, string parent, int position, int propertyCount, int children, int end)
        {
            switch (name)
            {
                case "Objects":
                case "Connections":
                    ReadNodes(children, end, name);
                    break;

                case "Material" when parent == "Objects" && propertyCount >= 2:
                    long material = ReadLong(ref position);
                    _materials[material] = ReadText(ref position);
                    break;

                case "Texture" when parent == "Objects" && propertyCount >= 2:
                    _currentTexture = ReadLong(ref position);
                    ReadNodes(children, end, name);
                    break;

                case "RelativeFilename" when parent == "Texture" && propertyCount == 1:
                    string file = ReadText(ref position).Replace('\\', '/');
                    _textures[_currentTexture] = file.Substring(file.LastIndexOf('/') + 1);
                    break;

                case "C" when parent == "Connections" && propertyCount == 4 && ReadText(ref position) == "OP":
                    long child = ReadLong(ref position);
                    long owner = ReadLong(ref position);
                    _links.Add((child, owner, ReadText(ref position)));
                    break;
            }
        }

        private long ReadLong(ref int position)
        {
            if (_data[position] != (byte)'L')
                return 0;
            long value = System.BitConverter.ToInt64(_data, position + 1);
            position += 9;
            return value;
        }

        // Names look like "Bodymat", a zero, a one and "Material". Only the first part is wanted.
        private string ReadText(ref int position)
        {
            if (_data[position] != (byte)'S')
                return "";
            int length = (int)System.BitConverter.ToUInt32(_data, position + 1);
            string text = Encoding.UTF8.GetString(_data, position + 5, length);
            position += 5 + length;
            int zero = text.IndexOf('\0');
            return zero >= 0 ? text.Substring(0, zero) : text;
        }
    }
}
