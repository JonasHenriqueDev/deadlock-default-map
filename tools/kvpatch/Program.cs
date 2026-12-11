// kvpatch <input_c> <output_c> <mode> [args]
//   xmas            : every "X.Xmas" event becomes a copy of event "X"; with no match it is muted
//   copy A B ...    : event A becomes a copy of event B
//   replace A B ... : replaces text A with B in every string value
using ValveResourceFormat;
using ValveResourceFormat.ResourceTypes;
using ValveKeyValue;

var (input, output, mode) = (args[0], args[1], args[2]);
using var res = new Resource();
res.Read(input);
var kv3 = (BinaryKV3)res.DataBlock!;
var root = kv3.Data.Root;
var changes = 0;

if (mode == "xmas")
{
    foreach (var key in root.Keys.ToList())
    {
        if (!key.EndsWith(".Xmas")) continue;
        var baseKey = key[..^5];
        if (root.TryGetValue(baseKey, out var baseEv))
        {
            root[key] = baseEv;
            Console.WriteLine($"{key} -> {baseKey}");
        }
        else
        {
            var ev = root[key];
            foreach (var f in ev.Keys.Where(k => k.StartsWith("vsnd_files")).ToList())
            {
                ev[f] = KVObject.Array(new[] { new KVObject("sounds/common/null.vsnd") });
            }
            Console.WriteLine($"{key} -> muted");
        }
        changes++;
    }
}
else if (mode == "copy")
{
    // copy A B ... : event A becomes a copy of event B
    for (var i = 3; i + 1 < args.Length; i += 2)
    {
        root[args[i]] = root[args[i + 1]];
        Console.WriteLine($"{args[i]} -> {args[i + 1]}");
        changes++;
    }
}
else if (mode == "replace")
{
    var pairs = new List<(string, string)>();
    for (var i = 3; i + 1 < args.Length; i += 2) pairs.Add((args[i], args[i + 1]));
    Walk(root);

    void Walk(KVObject node)
    {
        if (node.IsCollection)
        {
            foreach (var key in node.Keys.ToList())
            {
                var child = node[key];
                if (child.ValueType == KVValueType.String)
                {
                    var s = child.ToString();
                    var n = s;
                    foreach (var (a, b) in pairs) n = n.Replace(a, b);
                    if (n != s) { node[key] = new KVObject(n); changes++; Console.WriteLine($"{key}: {s} -> {n}"); }
                }
                else Walk(child);
            }
        }
        else if (node.IsArray)
        {
            var span = node.AsArraySpan();
            for (var i = 0; i < span.Length; i++)
            {
                if (span[i].ValueType == KVValueType.String)
                {
                    var s = span[i].ToString();
                    var n = s;
                    foreach (var (a, b) in pairs) n = n.Replace(a, b);
                    if (n != s) { span[i] = new KVObject(n); changes++; Console.WriteLine($"[{i}]: {s} -> {n}"); }
                }
                else Walk(span[i]);
            }
        }
    }
}

using (var fs = File.Create(output)) res.Serialize(fs);
Console.WriteLine($"{changes} changes, wrote {output}");
