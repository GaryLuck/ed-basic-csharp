using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

public class Program
{
    private static int _passed = 0;
    private static int _failed = 0;

    static void Main(string[] args)
    {
        Console.WriteLine("=== Ed Basic CSHARP Test Suite ===\n");
        
        TestPrintExpression();
        TestHelp();
        TestList();
        TestForLoop();
        TestArrayAccess();
        TestMultiStatement();
        
        Console.WriteLine($"\n✓ Passed: {_passed}");
        Console.WriteLine($"✗ Failed: {_failed}");
        
        Environment.Exit(_failed > 0 ? 1 : 0);
    }

    private static (int ExitCode, string Output) RunProgram(string input, int timeout = 5000)
    {
        // Find the root project directory by searching upward for ed-basic-csharp.csproj
        var currentDir = new DirectoryInfo(Directory.GetCurrentDirectory());
        var rootDir = currentDir;
        
        while (rootDir != null && !File.Exists(Path.Combine(rootDir.FullName, "ed-basic-csharp.csproj")))
        {
            rootDir = rootDir.Parent;
        }
        
        if (rootDir == null)
        {
            // Fallback: assume it's 2 levels up from test directory
            rootDir = new DirectoryInfo(Directory.GetCurrentDirectory()).Parent?.Parent;
        }
        
        var projPath = Path.Combine(rootDir.FullName, "ed-basic-csharp.csproj");
        
        var psi = new ProcessStartInfo("dotnet", $"run --project \"{projPath}\" --no-restore --verbosity quiet")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var proc = Process.Start(psi);
        proc.StandardInput.Write(input);
        proc.StandardInput.Close();

        var outputTask = proc.StandardOutput.ReadToEndAsync();
        var errorTask = proc.StandardError.ReadToEndAsync();

        if (!proc.WaitForExit(timeout))
        {
            try { proc.Kill(); } catch {}
            return (1, "TIMEOUT");
        }

        Task.WaitAll(outputTask, errorTask);
        var outText = outputTask.Result + "\n" + errorTask.Result;
        return (proc.ExitCode, outText);
    }

    static void TestPrintExpression()
    {
        var input = "print 1+2\nend\n";
        var (code, output) = RunProgram(input);
        if (code == 0 && output.Contains("3"))
        {
            Console.WriteLine("✓ PrintExpression: PASS");
            _passed++;
        }
        else
        {
            Console.WriteLine($"✗ PrintExpression: FAIL (output: {output})");
            _failed++;
        }
    }

    static void TestHelp()
    {
        var input = "help\nend\n";
        var (code, output) = RunProgram(input);
        if (code == 0 && output.Contains("Tiny Basic Help"))
        {
            Console.WriteLine("✓ Help: PASS");
            _passed++;
        }
        else
        {
            Console.WriteLine($"✗ Help: FAIL");
            _failed++;
        }
    }

    static void TestList()
    {
        var input = "10 print \"ten\"\n20 print \"twenty\"\nlist\nend\n";
        var (code, output) = RunProgram(input);
        if (code == 0 && output.Contains("10 print \"ten\"") && output.Contains("20 print \"twenty\""))
        {
            Console.WriteLine("✓ List: PASS");
            _passed++;
        }
        else
        {
            Console.WriteLine($"✗ List: FAIL");
            _failed++;
        }
    }

    static void TestForLoop()
    {
        var input = "10 for a = 1 to 3\n20 print a\n30 next a\nrun\nend\n";
        var (code, output) = RunProgram(input);
        if (code == 0 && output.Contains("1") && output.Contains("2") && output.Contains("3"))
        {
            Console.WriteLine("✓ ForLoop: PASS");
            _passed++;
        }
        else
        {
            Console.WriteLine($"✗ ForLoop: FAIL");
            _failed++;
        }
    }

    static void TestArrayAccess()
    {
        var input = "@(1)=5\nprint @(1)\nend\n";
        var (code, output) = RunProgram(input);
        if (code == 0 && output.Contains("5"))
        {
            Console.WriteLine("✓ ArrayAccess: PASS");
            _passed++;
        }
        else
        {
            Console.WriteLine($"✗ ArrayAccess: FAIL");
            _failed++;
        }
    }

    static void TestMultiStatement()
    {
        var input = "print 1:print 2\nend\n";
        var (code, output) = RunProgram(input);
        if (code == 0 && output.Contains("1") && output.Contains("2"))
        {
            Console.WriteLine("✓ MultiStatement: PASS");
            _passed++;
        }
        else
        {
            Console.WriteLine($"✗ MultiStatement: FAIL");
            _failed++;
        }
    }
}
