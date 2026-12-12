using Qr;
using System.Security.Cryptography;
using System.Xml.Linq;

// ReportLab reference matrices for byte-mode "hello", row-major 0/1 bytes.
var vectors = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "vectors.txt"));
if (vectors.Length != 160) throw new Exception("Missing reference vectors");
foreach (string line in vectors)
{
    var fields = line.Split(' ');
    int version = int.Parse(fields[0]);
    var level = (ErrorCorrection)int.Parse(fields[1]);
    int mask = int.Parse(fields[2]);
    var code = QrCode.Encode("hello", level, version, mask);
    CheckMatrix(code, fields[3]);
}

CheckMatrix(QrCode.Encode("01234567", mask: 0), "9888766C6B5076A00A64510FD204EE90CA177AA593DC0EDE4E09FE000100A903");
CheckMatrix(QrCode.Encode("HELLO WORLD", mask: 0), "4C1240BBFB84568FCA60ED756358070C8A58CDA10A44492AFE598922FC3A385B");
CheckMatrix(QrCode.Encode("é", mask: 0), "4EE714C15E99A9296D3F153CF904E72E7A2F044F51C2BCACD41C56D8AB5CB6C4");

static void CheckMatrix(QrCode code, string expected)
{
    var bytes = new List<byte>();
    for (int y = 0; y < code.Size; y++)
    for (int x = 0; x < code.Size; x++)
        bytes.Add((byte)(code[x,y] ? 1 : 0));
    if (Convert.ToHexString(SHA256.HashData(bytes.ToArray())) != expected)
        throw new Exception($"Matrix mismatch v{code.Version} mask {code.Mask} expected {expected}");
}

void Reject(Action action)
{
    try { action(); }
    catch (ArgumentException) { return; }
    throw new Exception("Invalid input accepted");
}

Reject(() => QrCode.Encode("x", mask: 8));
Reject(() => QrCode.Encode("x", version: 0));
Reject(() => QrCode.EncodeBytes(new byte[2954], ErrorCorrection.L));
Reject(() => QrCode.Encode(new string('a',15), version: 1));
if (QrCode.Encode(new string('1',7089), ErrorCorrection.L).Version != 40 ||
    QrCode.Encode(new string('A',4296), ErrorCorrection.L).Version != 40 ||
    QrCode.EncodeBytes(new byte[2953], ErrorCorrection.L).Version != 40 ||
    QrCode.Encode("🌍🌍🌍🌍").Version != 2)
    throw new Exception("Capacity mismatch");
var svg = XElement.Parse(QrCode.Encode("hello").ToSvg());
if (svg.Attribute("viewBox")?.Value != "0 0 29 29") throw new Exception("Invalid border");
Console.WriteLine("163 reference matrices, capacity, validation and SVG checks passed.");
