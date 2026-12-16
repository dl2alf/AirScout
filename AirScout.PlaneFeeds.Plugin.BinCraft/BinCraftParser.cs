using System;
using System.Collections.Generic;
using System.IO;
using ZstdNet;

public static class BinCraftParser
{
    // size of one packed struct binCraft record (no TRACKS_UUID build)
    private const int RECORD_SIZE = 112;

    // size limits per poll: 16 MiB compressed, 32 MiB raw/decoded
    public const int MAX_COMPRESSED_BYTES = 16 * 1024 * 1024;
    public const int MAX_RAW_BYTES = 32 * 1024 * 1024;

    public static Dictionary<string, object> Parse(byte[] data, bool zstdCompressed = false)
    {
        if (zstdCompressed)
        {
            if ((data != null) && (data.Length > MAX_COMPRESSED_BYTES))
                throw new InvalidDataException("binCraft: compressed data exceeds " + MAX_COMPRESSED_BYTES + " bytes");
            NativeLoader.LoadLibzstd();
            // limit the decoded size to 32 MiB and the zstd window to 32 MiB (2^25)
            var options = new DecompressionOptions(null, new Dictionary<ZSTD_dParameter, int> { { ZSTD_dParameter.ZSTD_d_windowLogMax, 25 } });
            using (var decompressor = new Decompressor(options))
            {
                data = decompressor.Unwrap(data, MAX_RAW_BYTES);
            }
        }

        var result = new Dictionary<string, object>();

        if ((data != null) && (data.Length > MAX_RAW_BYTES))
            throw new InvalidDataException("binCraft: data exceeds " + MAX_RAW_BYTES + " bytes");

        // the header occupies one complete record slot, the version is at offset 40
        if ((data == null) || (data.Length < 44))
            throw new InvalidDataException("binCraft: incomplete header");

        uint nowLow = BinaryUtils.ReadUInt32LE(data, 0);
        uint nowHigh = BinaryUtils.ReadUInt32LE(data, 4);
        int stride = (int)BinaryUtils.ReadUInt32LE(data, 8);
        uint globalAcCount = BinaryUtils.ReadUInt32LE(data, 12);
        uint globeIndex = BinaryUtils.ReadUInt32LE(data, 16);
        uint version = BinaryUtils.ReadUInt32LE(data, 40);

        // only the packed 112-byte (non-TRACKS_UUID) layout is supported
        // header version 20240218 (recorded) or 20250403 (readsb aircraft.h)
        if (stride <= 0)
            throw new InvalidDataException("binCraft: invalid record size " + stride);
        if ((stride != RECORD_SIZE) || ((version != 20240218) && (version != 20250403)))
            throw new InvalidDataException("binCraft: unsupported version " + version + " with record size " + stride);
        if (data.Length < stride)
            throw new InvalidDataException("binCraft: incomplete header");

        result["now"] = nowLow / 1000.0 + nowHigh * 4294967.296;
        // checked integral epoch milliseconds
        result["now_ms"] = checked((long)(((ulong)nowHigh << 32) | nowLow));
        result["version"] = version;
        result["stride"] = stride;
        result["global_ac_count_withpos"] = globalAcCount;
        result["globeIndex"] = globeIndex;

        result["south"] = BinaryUtils.ReadInt16LE(data, 20);
        result["west"] = BinaryUtils.ReadInt16LE(data, 22);
        result["north"] = BinaryUtils.ReadInt16LE(data, 24);
        result["east"] = BinaryUtils.ReadInt16LE(data, 26);

        var aircraftList = new List<Dictionary<string, object>>();

        for (int offset = stride; offset + stride <= data.Length; offset += stride)
        {
            var ac = new Dictionary<string, object>();

            // Correction example:
            int icao = BinaryUtils.ReadInt32LE(data, offset + 0);   // offset 0
            ac["hex"] = (icao & 0xFFFFFF).ToString("X6");

            ac["versionType"] = BinaryUtils.ReadUInt16LE(data, offset + 4);  // if present
            ac["flags"] = BinaryUtils.ReadUInt16LE(data, offset + 6);        // if present

            // validity flags of the packed struct binCraft (readsb aircraft.h)
            byte validByte0 = BinaryUtils.ReadByte(data, offset + 73);
            byte validByte1 = BinaryUtils.ReadByte(data, offset + 74);
            bool baroAltValid = ((validByte0 >> 4) & 1) != 0;
            bool geomAltValid = ((validByte0 >> 5) & 1) != 0;
            bool positionValid = ((validByte0 >> 6) & 1) != 0;
            bool gsValid = ((validByte0 >> 7) & 1) != 0;
            bool trackValid = ((validByte1 >> 3) & 1) != 0;

            ac["position_valid"] = positionValid;
            ac["lon"] = BinaryUtils.ReadInt32LE(data, offset + 8) / 1e6;
            ac["lat"] = BinaryUtils.ReadInt32LE(data, offset + 12) / 1e6;
            ac["alt_baro"] = baroAltValid ? BinaryUtils.ReadInt16LE(data, offset + 20) * 25 : (int?)null;
            ac["alt_geom"] = geomAltValid ? BinaryUtils.ReadInt16LE(data, offset + 22) * 25 : (int?)null;

            // ground speed at offset 34, track at offset 40 (offsets 24/26 are navigation fields)
            ac["gs"] = gsValid ? BinaryUtils.ReadInt16LE(data, offset + 34) / 10.0 : (double?)null;
            ac["track"] = trackValid ? BinaryUtils.ReadInt16LE(data, offset + 40) / 90.0 : (double?)null;

            // air/ground status: low nibble of offset 68, 1 = ground
            ac["ground"] = (BinaryUtils.ReadByte(data, offset + 68) & 0x0F) == 1;

            // signed position age in 1/10 s at offset 108
            ac["seen_pos"] = BinaryUtils.ReadInt32LE(data, offset + 108) / 10.0;

            aircraftList.Add(ac);
        }

        result["aircraft"] = aircraftList;
        return result;
    }

    private static string GetType(int t)
    {
        switch (t)
        {
            case 0: return "adsb_icao";
            case 1: return "adsb_icao_nt";
            case 2: return "adsr_icao";
            case 3: return "tisb_icao";
            case 4: return "adsc";
            case 5: return "mlat";
            case 6: return "other";
            case 7: return "mode_s";
            case 8: return "adsb_other";
            case 9: return "adsr_other";
            case 10: return "tisb_trackfile";
            case 11: return "tisb_other";
            case 12: return "mode_ac";
            default: return "unknown";
        }
    }

}
