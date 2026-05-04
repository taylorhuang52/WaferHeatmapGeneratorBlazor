using System;
using System.Collections.Generic;

namespace WaferHeatmap.Core
{
    /// <summary>
    /// Scoped service — holds parsed CSV data shared across pages.
    /// </summary>
    public class WaferDataStore
    {
        public string                          FileName   { get; private set; } = "";
        public string                          CsvBase    { get; private set; } = "";
        public byte[]                          CsvBytes   { get; private set; } = Array.Empty<byte>();
        public List<string>                    Headers    { get; private set; } = new();
        public List<string>                    ParamNames { get; private set; } = new();
        public Dictionary<int, List<DieRecord>> Wafers    { get; private set; } = new();
        public List<FullDieRecord>             FullDies   { get; private set; } = new();
        public bool                            HasData    => Wafers.Count > 0;

        public event Action? OnChanged;

        public void Load(string fileName, byte[] csvBytes)
        {
            FileName = fileName;
            CsvBase  = System.IO.Path.GetFileNameWithoutExtension(fileName);
            CsvBytes = csvBytes;

            var result = CsvParser.Parse(csvBytes);
            Headers    = result.Headers;
            ParamNames = result.ParamNames;
            Wafers     = result.Wafers;
            FullDies   = result.FullDies;

            OnChanged?.Invoke();
        }

        public void Clear()
        {
            FileName = ""; CsvBase = "";
            CsvBytes = Array.Empty<byte>();
            Headers  = new(); ParamNames = new();
            Wafers   = new(); FullDies   = new();
            OnChanged?.Invoke();
        }
    }
}
