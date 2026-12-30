package com.o0lp.waitr;

/**
 * Something that gives a value, and that may throw.
 *
 * @param <T> the type of the value
 * @param <X> what it can throw. Java works it out from the code.
 */
@FunctionalInterface
public interface ValueSource<T, X extends Exception> {
    /**
     * Reads the value once.
     *
     * @return the value, or null when there is none yet
     * @throws X when it can't be read
     */
    T get() throws X;
}
