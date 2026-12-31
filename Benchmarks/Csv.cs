using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BenchmarkDotNet.Attributes;
using CsvHelper;
using nietras.SeparatedValues;
using SprogCsvParser;

namespace benchmarks
{
    /// <summary>
    /// Every reader does the same work: read each record from a TextReader, trim and
    /// unescape its fields, and make a string of each one
    /// </summary>
    [MemoryDiagnoser]
    public class Csv
    {
        const int Records = 1_000;

        static readonly CsvReaderOptions HelperOptions = new() { HasHeader = false, TrimWhitespace = true };

        string _text = "";

        /// <summary>
        /// Quote the text fields, and put commas, newlines and quotes in some of them
        /// </summary>
        [Params(false, true)]
        public bool Quoted;

        [GlobalSetup]
        public void Setup()
        {
            var builder = new StringBuilder("Id,Name,City,Notes,Weight\r\n");

            for (var i = 0; i < Records; ++i)
                builder.Append(Quoted
                    ? $"{i},\"Person {i}\",\"Springfield, {i % 50}\",\"Said \"\"hello {i}\"\"\r\nand left\",{i % 100}.5\r\n"
                    : $"{i},Person {i},Springfield {i % 50},Said hello {i} and left,{i % 100}.5\r\n");

            _text = builder.ToString();

            // A comparison means nothing unless the readers agree
            Collector sprog = new([]), helper = new([]), sep = new([]);

            ReadSprog(ref sprog);
            ReadCsvHelper(ref helper);
            ReadSep(ref sep);

            if (sprog.Values.Count != (Records + 1) * 6)
                throw new InvalidOperationException("Sprog did not read every field");

            if (!sprog.Values.SequenceEqual(helper.Values))
                throw new InvalidOperationException("Sprog and CsvHelper do not agree");

            if (!sprog.Values.SequenceEqual(sep.Values))
                throw new InvalidOperationException("Sprog and Sep do not agree");
        }

        [Benchmark(Baseline = true)]
        public int SprogCsv()
        {
            var counter = new Counter();
            ReadSprog(ref counter);
            return counter.Total;
        }

        [Benchmark]
        public int CsvHelperCsv()
        {
            var counter = new Counter();
            ReadCsvHelper(ref counter);
            return counter.Total;
        }

        [Benchmark]
        public int SepCsv()
        {
            var counter = new Counter();
            ReadSep(ref counter);
            return counter.Total;
        }

        void ReadSprog<T>(ref T sink) where T : struct, ISink
        {
            using var csv = new SprogCsvReader(new StringReader(_text));

            while (csv.Read())
            {
                for (var i = 0; i < csv.Fields.Count; ++i)
                    sink.Field(csv.Fields[i]);

                sink.EndRecord();
            }
        }

        void ReadCsvHelper<T>(ref T sink) where T : struct, ISink
        {
            using var csv = CsvReader.Create(new StringReader(_text), HelperOptions);

            while (csv.Read())
            {
                for (var i = 0; i < csv.FieldCount; ++i)
                    sink.Field(csv.GetString(i));

                sink.EndRecord();
            }
        }

        void ReadSep<T>(ref T sink) where T : struct, ISink
        {
            using var csv = Sep.New(',')
                .Reader(o => o with { HasHeader = false, Unescape = true, Trim = SepTrim.All })
                .From(new StringReader(_text));

            foreach (var record in csv)
            {
                for (var i = 0; i < record.ColCount; ++i)
                    sink.Field(record[i].ToString());

                sink.EndRecord();
            }
        }

        /// <summary>
        /// Implemented by structs, so that the calls can be inlined
        /// </summary>
        interface ISink
        {
            void Field(string value);
            void EndRecord();
        }

        struct Counter : ISink
        {
            public int Total;

            public void Field(string value) => Total += value.Length;
            public void EndRecord() => ++Total;
        }

        readonly record struct Collector(List<string?> Values) : ISink
        {
            public void Field(string value) => Values.Add(value);
            public void EndRecord() => Values.Add(null);
        }
    }
}
