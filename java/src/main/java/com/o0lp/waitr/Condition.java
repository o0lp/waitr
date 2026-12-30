package com.o0lp.waitr;

/**
 * Something that is true or false, and that may throw.
 *
 * @param <X> what it can throw. Java works it out from the code.
 */
@FunctionalInterface
public interface Condition<X extends Exception> {
    /**
     * Checks it once.
     *
     * @return whether it is met
     * @throws X when it can't be checked
     */
    boolean check() throws X;
}
