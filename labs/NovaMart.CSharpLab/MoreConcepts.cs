using System.Runtime.CompilerServices;

// The remaining C# interview topics. Call MoreConcepts.Run() at the end of Program.cs.
public static class MoreConcepts
{
    public static void Run()
    {
        Console.WriteLine("\n--- More concepts ---");
        var calculator = new Calculator();

        // METHOD OVERLOADING (compile-time polymorphism): same name, different parameters.
        Console.WriteLine($"{calculator.Add(1, 2)} {calculator.Add(1.5, 2.5)} {calculator.Add(1, 2, 3, 4)}");

        // DELEGATE: a type-safe pointer to a method. Func and Action are built-in delegate types.
        Discount discount = price => price * 0.9m;
        discount += price => price - 100;             // MULTICAST: only the last return value is kept
        Console.WriteLine($"Delegate result: {discount(1000)}");

        // OVERRIDE vs NEW
        Animal animal = new Dog();
        Console.WriteLine($"override: {animal.Speak()}, new (hidden): {animal.Name()}, as Dog: {((Dog)animal).Name()}");

        // EXPLICIT INTERFACE IMPLEMENTATION: two interfaces with the same member name.
        var report = new Report();
        Console.WriteLine($"{((IPdf)report).Export()} / {((ICsv)report).Export()}");

        // USING + IDisposable: frees files, sockets and connections at a known time.
        using (var resource = new Resource("file"))
            resource.Use();                           // Dispose() runs here, even after an exception

        // GARBAGE COLLECTOR: frees managed memory automatically, in generations 0, 1 and 2.
        var data = new byte[1000];
        Console.WriteLine($"Generation of new object: {GC.GetGeneration(data)}");
        GC.Collect();                                 // demo only; do not call this in real code
        Console.WriteLine($"After one collection: {GC.GetGeneration(data)}");

        // LOCK: without it, count++ from many threads loses updates.
        var counter = new Counter();
        Parallel.For(0, 10_000, _ => counter.Increment());
        Console.WriteLine($"Count: {counter.Value}");

        // DYNAMIC: type checks happen at run time. Avoid unless there is no other way.
        dynamic anything = "text";
        Console.WriteLine(anything.Length);
        anything = 42;                                // allowed: now it is an int

        // INDEXER
        var week = new Week { [0] = "Mon" };
        Console.WriteLine(week[0]);

        // TRY / CATCH / FINALLY with an exception filter
        try
        {
            _ = int.Parse("abc");
        }
        catch (FormatException ex) when (ex.Message.Contains("abc"))
        {
            Console.WriteLine("Bad number");
        }
        finally
        {
            Console.WriteLine("finally always runs");
        }

        // NULL operators and value tuples
        string? missing = null;
        Console.WriteLine(missing?.Length ?? -1);
        var (min, max) = MinMax([5, 1, 9]);
        Console.WriteLine($"{min} {max} {new Money2(1, "INR") == new Money2(1, "INR")}"); // record equality: True
    }

    // STATIC method + tuple return
    private static (int Min, int Max) MinMax(int[] values) => (values.Min(), values.Max());

    private delegate decimal Discount(decimal price);   // CUSTOM DELEGATE TYPE
}

public partial class Calculator                          // PARTIAL CLASS: split across declarations
{
    public int Add(int a, int b) => a + b;
    public double Add(double a, double b) => a + b;
}

public partial class Calculator
{
    public int Add(params int[] values) => values.Sum(); // params: any number of arguments
}

public record struct Money2(decimal Amount, string Currency);

public class Animal
{
    public virtual string Speak() => "...";
    public string Name() => "Animal";
}

public class Dog : Animal
{
    public sealed override string Speak() => "Woof";     // chosen by the OBJECT type
    public new string Name() => "Dog";                   // chosen by the VARIABLE type
}

public interface IPdf { string Export(); }
public interface ICsv { string Export(); }

public class Report : IPdf, ICsv
{
    string IPdf.Export() => "pdf";
    string ICsv.Export() => "csv";
}

public sealed class Resource(string name) : IDisposable
{
    public void Use([CallerMemberName] string caller = "") => Console.WriteLine($"Using {name} from {caller}");
    public void Dispose() => Console.WriteLine($"Disposed {name}");
}

public class Counter
{
    private readonly Lock _gate = new();                 // .NET 9+ dedicated lock type
    public int Value { get; private set; }

    public void Increment()
    {
        lock (_gate) Value++;
    }
}

public class Week
{
    private readonly string[] _days = new string[7];     // readonly: assigned once
    public const int Length = 7;                         // const: fixed at compile time
    public string this[int index] { get => _days[index]; set => _days[index] = value; }
}
