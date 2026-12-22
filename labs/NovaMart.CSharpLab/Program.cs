// C# practice lab. Change values, run again, and predict the output first.
using System.Collections;
using System.Diagnostics;
using System.Text;

Title("Value type vs reference type");
int a = 10; int b = a; b++;                    // value type: b is a separate copy
int[] x = [1, 2]; int[] y = x; y[0] = 99;      // reference type: x and y point to one array
Console.WriteLine($"a={a}, b={b}, x[0]={x[0]}");

Title("Type casting");
int small = 100;
long big = small;                              // implicit: cannot lose data
double pi = 3.99;
int cut = (int)pi;                             // explicit: truncates to 3
int rounded = Convert.ToInt32(pi);             // Convert rounds to 4
object boxed = small;                          // boxing: value copied to the heap
int unboxed = (int)boxed;                      // unboxing: needs an explicit cast
string? notText = boxed as string;             // "as" gives null instead of an exception
bool parsed = int.TryParse("abc", out int n);  // safe parsing
Console.WriteLine($"{big} {cut} {rounded} {unboxed} {notText is null} {parsed} {n}");
if (boxed is int number) Console.WriteLine($"Pattern matching found {number}");

Title("ref, out, in");
int counter = 1;
Increment(ref counter);                        // ref: must be set before the call
Split(17, 5, out int quotient, out int remainder); // out: the method must set them
Console.WriteLine($"{counter} {quotient} {remainder} {Double(in counter)}"); // in: read-only reference

Title("string vs StringBuilder");
var watch = Stopwatch.StartNew();
string text = "";
for (int i = 0; i < 20_000; i++) text += "x";  // strings are immutable: a new one each time
Console.WriteLine($"string +=     : {watch.Elapsed.TotalMilliseconds:F1} ms");
watch.Restart();
var builder = new StringBuilder();
for (int i = 0; i < 20_000; i++) builder.Append('x'); // one growing buffer
Console.WriteLine($"StringBuilder : {watch.Elapsed.TotalMilliseconds:F1} ms");

Title("Non-generic collections (legacy: know them, avoid them)");
var arrayList = new ArrayList { 1, "two", 3.0 };   // stores object, so values are boxed
var hashtable = new Hashtable { ["one"] = 1, [2] = "two" }; // no type safety
Console.WriteLine($"ArrayList: {arrayList.Count} items, Hashtable: {hashtable["one"]}");

Title("Generic collections");
var list = new List<int> { 5, 3, 8 }; list.Add(1); list.Sort();
var dictionary = new Dictionary<string, int> { ["apple"] = 3 };
dictionary.TryAdd("apple", 9);                 // ignored: key already exists
var queue = new Queue<string>(); queue.Enqueue("first"); queue.Enqueue("second");
var stack = new Stack<string>(); stack.Push("first"); stack.Push("second");
var set = new HashSet<int> { 1, 1, 2 };        // duplicates are dropped
var linked = new LinkedList<int>([1, 2, 3]); linked.AddFirst(0);
var sorted = new SortedDictionary<string, int> { ["b"] = 2, ["a"] = 1 };
Console.WriteLine($"List: {string.Join(",", list)}");
Console.WriteLine($"Dictionary apple={dictionary["apple"]}");
Console.WriteLine($"Queue (FIFO): {queue.Dequeue()}  Stack (LIFO): {stack.Pop()}");
Console.WriteLine($"HashSet: {set.Count}  LinkedList first: {linked.First!.Value}  Sorted first: {sorted.Keys.First()}");

Title("Generic class and generic method");
var box = new Box<string>("hello");
Console.WriteLine($"{box.Value} {Max(3, 9)} {Max("apple", "mango")}");

Title("Delegates, lambdas, events");
Func<int, int, int> add = (l, r) => l + r;     // returns a value
Action<string> print = Console.WriteLine;      // returns nothing
Predicate<int> isEven = v => v % 2 == 0;       // returns bool
print($"{add(2, 3)} {isEven(4)}");
var button = new Button();
button.Clicked += (_, _) => print("Button clicked (event handler ran)");
button.Click();

Title("LINQ");
var orders = new[]
{
    new Order("Asha", "Books", 300), new Order("Ravi", "Electronics", 4500),
    new Order("Asha", "Electronics", 1200)
};
var totals = orders.GroupBy(o => o.Customer)
                   .Select(g => new { Customer = g.Key, Total = g.Sum(o => o.Amount) })
                   .OrderByDescending(r => r.Total);
foreach (var row in totals) print($"{row.Customer}: {row.Total}");
var deferred = list.Where(v => v > 2);         // not executed yet
list.Add(100);
print($"Deferred execution sees the new item: {string.Join(",", deferred)}");

Title("Interfaces and polymorphism");
IShape[] shapes = [new Circle(2), new Rectangle(3, 4)];
foreach (var shape in shapes) print($"{shape.GetType().Name}: {shape.Area():F2}");

Title("async / await");
var first = DelayedAsync("A", 300);
var second = DelayedAsync("B", 300);
watch.Restart();
var both = await Task.WhenAll(first, second);  // both wait at the same time
print($"{string.Join("+", both)} finished in about {watch.ElapsedMilliseconds} ms, not 600");

MoreConcepts.Run();

// ---- local functions ----
static void Title(string t) => Console.WriteLine($"\n=== {t} ===");
static void Increment(ref int value) => value++;
static void Split(int value, int by, out int q, out int r) { q = value / by; r = value % by; }
static int Double(in int value) => value * 2;
static T Max<T>(T l, T r) where T : IComparable<T> => l.CompareTo(r) >= 0 ? l : r;
static async Task<string> DelayedAsync(string name, int ms) { await Task.Delay(ms); return name; }

// ---- types (must come after the top-level code) ----
record Order(string Customer, string Category, decimal Amount);
class Box<T>(T value) { public T Value { get; } = value; }
class Button
{
    public event EventHandler? Clicked;                        // publisher
    public void Click() => Clicked?.Invoke(this, EventArgs.Empty); // ?. = only if subscribed
}
interface IShape { double Area(); }
class Circle(double radius) : IShape { public double Area() => Math.PI * radius * radius; }
class Rectangle(double width, double height) : IShape { public double Area() => width * height; }
