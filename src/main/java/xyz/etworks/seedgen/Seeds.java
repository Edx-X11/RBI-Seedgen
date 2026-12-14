package xyz.etworks.seedgen;

import java.io.IOException;
import java.io.InputStream;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.security.SecureRandom;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.Collections;
import java.util.List;
import java.util.Random;

/**
 * Minecraft seeds: from text exactly as Minecraft: Java Edition reads the seed box, random, as a
 * memorable phrase, or the seed of the day. No dependencies.
 */
public final class Seeds {
    private Seeds() {}

    /** The text that names the daily seed for a date, hashed with SHA-256. Changing it changes every daily seed. */
    public static final String DAILY_PREFIX = "rbi-seedgen:daily:";

    private static final SecureRandom RANDOM = new SecureRandom();
    private static volatile Words words;

    /**
     * The seed Minecraft: Java Edition makes from what's typed in the "Seed for the World Generator" box:
     * the text is trimmed; a whole number in range is used as it is; anything else becomes its
     * {@link String#hashCode()}. Returns {@code null} for empty text, which Minecraft turns into a random seed.
     */
    public static Long fromText(String text) {
        if (text == null) return null;
        String s = text.strip();
        if (s.isEmpty()) return null;
        try {
            return Long.parseLong(s);
        } catch (NumberFormatException notANumber) {
            return (long) s.hashCode();
        }
    }

    /** True if Minecraft reads this text as a number rather than hashing it. */
    public static boolean isNumeric(String text) {
        if (text == null || text.strip().isEmpty()) return false;
        try { Long.parseLong(text.strip()); return true; } catch (NumberFormatException e) { return false; }
    }

    /** A random 64-bit seed, from a cryptographic source. */
    public static long random() { return RANDOM.nextLong(); }

    /** {@code count} different random seeds. */
    public static List<Long> random(int count) {
        if (count < 1 || count > 100_000) throw new IllegalArgumentException("count must be 1 to 100000");
        var seen = new java.util.LinkedHashSet<Long>();
        while (seen.size() < count) seen.add(random());
        return new ArrayList<>(seen);
    }

    /** A random memorable phrase like "misty quiet harbor": type it in Minecraft's seed box to get {@link #fromText(String)} of it. */
    public static String phrase(Random random) {
        Words w = words();
        String a = w.adjectives.get(random.nextInt(w.adjectives.size()));
        String b;
        do { b = w.adjectives.get(random.nextInt(w.adjectives.size())); } while (b.equals(a));
        return a + " " + b + " " + w.nouns.get(random.nextInt(w.nouns.size()));
    }

    public static String phrase() { return phrase(RANDOM); }

    /** The seed of the day: the first 8 bytes of SHA-256("rbi-seedgen:daily:" + ISO date), big-endian. The same everywhere. */
    public static long daily(LocalDate date) {
        try {
            byte[] h = MessageDigest.getInstance("SHA-256").digest((DAILY_PREFIX + date).getBytes(StandardCharsets.UTF_8));
            long v = 0;
            for (int i = 0; i < 8; i++) v = (v << 8) | (h[i] & 0xff);
            return v;
        } catch (NoSuchAlgorithmException e) {
            throw new IllegalStateException("SHA-256 is missing from this Java", e);
        }
    }

    /** The phrase word lists, from the same words.txt the website uses. */
    public static Words words() {
        Words w = words;
        if (w == null) {
            try (InputStream in = Seeds.class.getResourceAsStream("words.txt")) {
                if (in == null) throw new IllegalStateException("words.txt is missing from the jar");
                w = Words.parse(new String(in.readAllBytes(), StandardCharsets.UTF_8));
            } catch (IOException e) {
                throw new IllegalStateException(e);
            }
            words = w;
        }
        return w;
    }

    public record Words(List<String> adjectives, List<String> nouns) {
        static Words parse(String text) {
            List<String> adj = new ArrayList<>(), noun = new ArrayList<>();
            List<String> into = null;
            for (String line : text.split("\n")) {
                line = line.strip();
                if (line.isEmpty() || line.startsWith("#")) continue;
                if (line.equals("[adjectives]")) into = adj;
                else if (line.equals("[nouns]")) into = noun;
                else if (into != null) into.add(line);
            }
            return new Words(Collections.unmodifiableList(adj), Collections.unmodifiableList(noun));
        }
    }
}
