package xyz.etworks.seedgen;

import java.io.ByteArrayOutputStream;
import java.io.DataOutputStream;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.util.List;
import java.util.Locale;
import java.util.zip.GZIPOutputStream;

/** Writes a list of seeds as text, JSON, CSV, server.properties or Minecraft NBT. */
public final class Export {
    private Export() {}

    public enum Format {
        TXT("txt"), JSON("json"), CSV("csv"), PROPERTIES("properties"), NBT("nbt");
        public final String extension;
        Format(String extension) { this.extension = extension; }
        public static Format of(String name) {
            for (Format f : values()) if (f.extension.equalsIgnoreCase(name) || f.name().equalsIgnoreCase(name)) return f;
            throw new IllegalArgumentException("Unknown format " + name + ". Use txt, json, csv, properties or nbt.");
        }
    }

    /** A seed and where it came from (the typed text or phrase, or null for a random seed). */
    public record Entry(long seed, String source) {}

    public static byte[] write(Format format, List<Entry> entries) {
        return switch (format) {
            case TXT -> text(entries).getBytes(StandardCharsets.UTF_8);
            case JSON -> json(entries).getBytes(StandardCharsets.UTF_8);
            case CSV -> csv(entries).getBytes(StandardCharsets.UTF_8);
            case PROPERTIES -> properties(entries).getBytes(StandardCharsets.UTF_8);
            case NBT -> nbt(entries);
        };
    }

    static String text(List<Entry> entries) {
        var sb = new StringBuilder();
        for (Entry e : entries) sb.append(e.seed()).append('\n');
        return sb.toString();
    }

    /** Seeds are written as strings too, because JavaScript can't hold every 64-bit number exactly. */
    static String json(List<Entry> entries) {
        var sb = new StringBuilder("{\n  \"generator\": \"RBI Seedgen\",\n  \"seeds\": [");
        for (int i = 0; i < entries.size(); i++) {
            Entry e = entries.get(i);
            sb.append(i == 0 ? "\n" : ",\n").append("    { \"seed\": \"").append(e.seed()).append('"');
            if (e.source() != null) sb.append(", \"from\": ").append(quote(e.source()));
            sb.append(" }");
        }
        return sb.append(entries.isEmpty() ? "]\n}\n" : "\n  ]\n}\n").toString();
    }

    static String csv(List<Entry> entries) {
        var sb = new StringBuilder("seed,from\r\n");
        for (Entry e : entries) {
            sb.append(e.seed()).append(',');
            if (e.source() != null) sb.append('"').append(e.source().replace("\"", "\"\"")).append('"');
            sb.append("\r\n");
        }
        return sb.toString();
    }

    /** The first seed as level-seed=, the rest as comments to swap in. */
    static String properties(List<Entry> entries) {
        var sb = new StringBuilder("# Minecraft server.properties seed from RBI Seedgen. Applies to a new world only.\n");
        for (int i = 0; i < entries.size(); i++) {
            Entry e = entries.get(i);
            if (e.source() != null) sb.append(i == 0 ? "" : "#").append("# from: ").append(e.source().replace("\n", " ")).append('\n');
            sb.append(i == 0 ? "" : "#").append("level-seed=").append(e.seed()).append('\n');
        }
        return sb.toString();
    }

    /**
     * Gzipped NBT, the format Minecraft uses for its own data files: an unnamed compound with
     * "generator" (string), "seeds" (list of longs) and "sources" (list of strings, empty for random seeds).
     */
    static byte[] nbt(List<Entry> entries) {
        try {
            var raw = new ByteArrayOutputStream();
            var out = new DataOutputStream(raw);
            out.writeByte(10); out.writeUTF("");                       // TAG_Compound ""
            out.writeByte(8); out.writeUTF("generator"); out.writeUTF("RBI Seedgen");
            out.writeByte(9); out.writeUTF("seeds"); out.writeByte(4); out.writeInt(entries.size());
            for (Entry e : entries) out.writeLong(e.seed());
            out.writeByte(9); out.writeUTF("sources"); out.writeByte(8); out.writeInt(entries.size());
            for (Entry e : entries) out.writeUTF(e.source() == null ? "" : e.source());
            out.writeByte(0);                                          // TAG_End
            out.flush();
            var gz = new ByteArrayOutputStream();
            try (var z = new GZIPOutputStream(gz)) { z.write(raw.toByteArray()); }
            return gz.toByteArray();
        } catch (IOException e) {
            throw new IllegalStateException(e);
        }
    }

    static String quote(String s) {
        var sb = new StringBuilder("\"");
        for (char c : s.toCharArray()) {
            switch (c) {
                case '"' -> sb.append("\\\"");
                case '\\' -> sb.append("\\\\");
                case '\n' -> sb.append("\\n");
                case '\r' -> sb.append("\\r");
                case '\t' -> sb.append("\\t");
                default -> { if (c < 0x20) sb.append(String.format(Locale.ROOT, "\\u%04x", (int) c)); else sb.append(c); }
            }
        }
        return sb.append('"').toString();
    }
}
