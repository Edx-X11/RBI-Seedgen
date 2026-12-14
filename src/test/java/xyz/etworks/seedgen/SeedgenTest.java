package xyz.etworks.seedgen;

import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.DataInputStream;
import java.io.PrintStream;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.time.LocalDate;
import java.util.List;
import java.util.Random;
import java.util.zip.GZIPInputStream;

/** Tests with no dependencies: run with java -cp build/classes:build/test xyz.etworks.seedgen.SeedgenTest spec */
public final class SeedgenTest {
    static int passed, failed;

    static void check(boolean ok, String what) {
        if (ok) passed++; else { failed++; System.err.println("FAIL: " + what); }
    }
    static String unescape(String s) {
        var m = java.util.regex.Pattern.compile("\\\\u([0-9a-fA-F]{4})").matcher(s.replace("\\t", "\t").replace("\\s", " ").replace("\\n", "\n"));
        var sb = new StringBuilder();
        while (m.find()) m.appendReplacement(sb, java.util.regex.Matcher.quoteReplacement(String.valueOf((char) Integer.parseInt(m.group(1), 16))));
        return m.appendTail(sb).toString();
    }

    static void eq(Object want, Object got, String what) { check(java.util.Objects.equals(want, got), what + ": wanted " + want + ", got " + got); }

    public static void main(String[] args) throws Exception {
        Path spec = Path.of(args.length > 0 ? args[0] : "spec");

        // text seeds: every line of spec/text-vectors.tsv (shared with the website's tests)
        int n = 0;
        for (String line : Files.readAllLines(spec.resolve("text-vectors.tsv"), StandardCharsets.UTF_8)) {
            if (line.isEmpty() || line.startsWith("#")) continue;
            String[] p = line.split("\t", -1);
            String text = unescape(p[0]);
            Long want = p[1].equals("random") ? null : Long.parseLong(p[1]);
            eq(want, Seeds.fromText(text), "fromText(" + p[0] + ")");
            n++;
        }
        check(n >= 20, "there are text vectors");
        eq((long) "glacier".hashCode(), Seeds.fromText("glacier"), "text is String.hashCode");
        check(Seeds.isNumeric(" 42 ") && !Seeds.isNumeric("42a") && !Seeds.isNumeric(""), "isNumeric");

        // daily seeds: spec/daily-vectors.tsv
        for (String line : Files.readAllLines(spec.resolve("daily-vectors.tsv"))) {
            if (line.isEmpty() || line.startsWith("#")) continue;
            String[] p = line.split("\t");
            eq(Long.parseLong(p[1]), Seeds.daily(LocalDate.parse(p[0])), "daily(" + p[0] + ")");
        }
        check(Seeds.daily(LocalDate.of(2026, 12, 14)) != Seeds.daily(LocalDate.of(2026, 12, 15)), "days differ");

        // phrases: three words from the lists, two different adjectives, and the seed is the phrase's hash
        var w = Seeds.words();
        check(w.adjectives().size() >= 100 && w.nouns().size() >= 100, "word lists load");
        Random r = new Random(7);
        for (int i = 0; i < 500; i++) {
            String p = Seeds.phrase(r);
            String[] parts = p.split(" ");
            check(parts.length == 3 && w.adjectives().contains(parts[0]) && w.adjectives().contains(parts[1]) && !parts[0].equals(parts[1]) && w.nouns().contains(parts[2]), "phrase shape: " + p);
            check(!Seeds.isNumeric(p), "a phrase is never read as a number");
        }

        // random: distinct
        eq(1000, new java.util.HashSet<>(Seeds.random(1000)).size(), "1000 different random seeds");

        // exports
        var entries = List.of(new Export.Entry(-4593733474930919970L, null), new Export.Entry(99162322L, "he said \"hi\"\nok"));
        eq("-4593733474930919970\n99162322\n", new String(Export.write(Export.Format.TXT, entries)), "txt");
        String json = new String(Export.write(Export.Format.JSON, entries), StandardCharsets.UTF_8);
        check(json.contains("\"seed\": \"-4593733474930919970\"") && json.contains("\"from\": \"he said \\\"hi\\\"\\nok\""), "json escapes: " + json);
        String csv = new String(Export.write(Export.Format.CSV, entries));
        check(csv.startsWith("seed,from\r\n-4593733474930919970,\r\n99162322,\"he said \"\"hi\"\""), "csv quotes: " + csv);
        String props = new String(Export.write(Export.Format.PROPERTIES, entries));
        check(props.contains("\nlevel-seed=-4593733474930919970\n") && props.contains("#level-seed=99162322") && !props.contains("\nok"), "properties: " + props);

        // NBT: read it back the way Minecraft would
        byte[] nbt = Export.write(Export.Format.NBT, entries);
        try (var in = new DataInputStream(new GZIPInputStream(new ByteArrayInputStream(nbt)))) {
            eq(10, (int) in.readByte(), "root is a compound"); eq("", in.readUTF(), "root name");
            eq(8, (int) in.readByte(), "generator tag"); eq("generator", in.readUTF(), "generator name"); eq("RBI Seedgen", in.readUTF(), "generator value");
            eq(9, (int) in.readByte(), "seeds is a list"); eq("seeds", in.readUTF(), "seeds name"); eq(4, (int) in.readByte(), "of longs"); eq(2, in.readInt(), "two seeds");
            eq(-4593733474930919970L, in.readLong(), "first seed"); eq(99162322L, in.readLong(), "second seed");
            eq(9, (int) in.readByte(), "sources list"); eq("sources", in.readUTF(), "sources name"); eq(8, (int) in.readByte(), "of strings"); eq(2, in.readInt(), "two sources");
            eq("", in.readUTF(), "random has no source"); eq("he said \"hi\"\nok", in.readUTF(), "second source");
            eq(0, (int) in.readByte(), "end"); eq(-1, in.read(), "nothing after");
        }
        eq(Export.Format.NBT, Export.Format.of("NBT"), "format names");
        // the samples the website's tests compare against are what this library writes
        var sample = List.of(new Export.Entry(-4593733474930919970L, null), new Export.Entry(99162322L, "Māddie said \"hi\"\n🐑\u0000"), new Export.Entry(Long.MIN_VALUE, "misty quiet harbor"));
        for (var f : Export.Format.values()) {
            byte[] b = Export.write(f, sample);
            if (f == Export.Format.NBT) b = new GZIPInputStream(new ByteArrayInputStream(b)).readAllBytes();
            check(java.util.Arrays.equals(Files.readAllBytes(spec.resolve("export-sample." + f.extension + (f == Export.Format.NBT ? ".raw" : ""))), b), "spec/export-sample." + f.extension + " matches");
        }

        // the command
        var out = new ByteArrayOutputStream(); var err = new ByteArrayOutputStream();
        eq(0, Main.run(new String[]{"text", "hello"}, new PrintStream(out), new PrintStream(err)), "seedgen text");
        check(out.toString().startsWith("99162322\n"), "seedgen text hello: " + out);
        out.reset();
        eq(0, Main.run(new String[]{"today", "--date", "2026-12-14"}, new PrintStream(out), new PrintStream(err)), "seedgen today");
        eq(Seeds.daily(LocalDate.of(2026, 12, 14)) + "\n", out.toString(), "seedgen today --date");
        eq(2, Main.run(new String[]{"export", "nbt"}, new PrintStream(out), new PrintStream(err)), "nbt needs --out");
        eq(2, Main.run(new String[]{"random", "0"}, new PrintStream(out), new PrintStream(err)), "bad count");
        eq(2, Main.run(new String[]{"nope"}, new PrintStream(out), new PrintStream(err)), "unknown command");

        System.out.println(passed + " passed, " + failed + " failed");
        if (failed > 0) System.exit(1);
    }
}
