// Ed Davis. Tiny Basic that can play Star Trek
// Supports: end, list, load, new, run, save
// gosub/return, goto, if, input, print, multi-statement lines (:)
// a single numeric array: @(n), and rnd(n)

using System;
using System.IO;
using System.Text;
using System.Collections.Generic;

class Program
{
    private const int MaxLines = 7000;
    private const int MaxVars = 26;
    private const int AtMax = 1000;

    private static readonly string[] _program = new string[MaxLines + 1];
    private static readonly int[] _vars = new int[MaxVars + 1];
    private static readonly int[] _atArray = new int[AtMax];

    private static readonly Stack<int> _gosubLineStack = new Stack<int>();
    private static readonly Stack<int> _gosubTextPosStack = new Stack<int>();

    private static readonly int[] _forVar = new int[MaxVars];
    private static readonly int[] _forLimit = new int[MaxVars];
    private static readonly int[] _forLine = new int[MaxVars];
    private static readonly int[] _forPos = new int[MaxVars];

    private static string _token = "", _tokenType = ""; // current token, and it's type
    private static string _currentLineText = "", _currentChar = ""; // current program line, current character
    private static int _currentLine, _textPos; // position in current line
    private static int _number; // last number read by scanner
    private static bool _hasErrors;
    private static bool _tracing;

    private static TimeSpan _timeStart;
    private static readonly Random _random = new Random();

    static void Main(string[] args)
    {
        NewProgram();
        Help();
        while (true)
        {
            _hasErrors = false;
            Console.Write("c#> ");
            string? input = Console.ReadLine();
            if (input == null)
                break;
            
            _program[0] = input;
            if (!string.IsNullOrEmpty(_program[0]))
            {
                InitLex(0);
                if (_tokenType == "number")
                {
                    ValidateLineNumber();
                    _program[_number] = _program[0].Substring(_textPos - 1);
                }
                else
                {
                    ProcessCommand();
                }
            }
        }
    }

    static void ProcessCommand()
    {
        bool running = false;
        while (true)
        {
            if (_tracing && _token.Length > 0 && _token[0] != ':')
                Console.WriteLine("[" + _currentLine + "] " + _token + " " + _currentChar + " " + _currentLineText.Substring(_textPos - 1));

            switch (_token)
            {
                case "bye":
                case "quit":
                    NextToken();
                    Environment.Exit(1);
                    break;
                case "end":
                case "stop":
                    NextToken();
                    return;
                case "clear":
                    NextToken();
                    ClearVars();
                    return;
                case "help":
                    NextToken();
                    Help();
                    return;
                case "list":
                    NextToken();
                    ListStmt();
                    return;
                case "load":
                    NextToken();
                    LoadStmt();
                    return;
                case "new":
                    NextToken();
                    NewProgram();
                    return;
                case "run":
                    NextToken();
                    RunStmt();
                    running = true;
                    break;
                case "save":
                    NextToken();
                    SaveStmt();
                    return;
                case "tron":
                    NextToken();
                    _tracing = true;
                    break;
                case "troff":
                    NextToken();
                    _tracing = false;
                    break;
                case "cls":
                    NextToken();
                    Console.Clear();
                    break;
                case "for":
                    NextToken();
                    ForStmt();
                    break;
                case "gosub":
                    NextToken();
                    GosubStmt();
                    break;
                case "goto":
                    NextToken();
                    GotoStmt();
                    break;
                case "if":
                    NextToken();
                    IfStmt();
                    break;
                case "input":
                    NextToken();
                    InputStmt();
                    break;
                case "next":
                    NextToken();
                    NextStmt();
                    break;
                case "print":
                case "?":
                    NextToken();
                    PrintStmt();
                    break;
                case "return":
                    NextToken();
                    ReturnStmt();
                    break;
                case "@":
                    NextToken();
                    ArrayAssign();
                    break;
                case ":":
                    NextToken();
                    break;
                case "":
                    break;
                default:
                    if (_token == "let") NextToken();
                    if (_tokenType == "ident")
                    {
                        Assign();
                    }
                    else
                    {
                        Console.WriteLine("Unknown token " + _token + " at line " + _currentLine);
                        _hasErrors = true;
                    }
                    break;
            }

            if (_hasErrors) return;
            if (_currentLine + 1 >= _program.Length)
            {
                ShowTime(running);
                return;
            }

            while (_token == "")
            {
                if (_currentLine == 0 || _currentLine + 1 >= _program.Length)
                {
                    ShowTime(running);
                    return;
                }
                InitLex(_currentLine + 1);
            }
        }
    }

    static void ShowTime(bool running)
    {
        TimeSpan timeNow = (DateTime.UtcNow - new DateTime(1970, 1, 1));
        if (running)
            Console.WriteLine("Took : " + (timeNow.TotalSeconds - _timeStart.TotalSeconds) + " seconds");
    }

    static void Help()
    {
        Console.WriteLine("+---------------------- Tiny Basic Help (C#)--------------------------+");
        Console.WriteLine("| bye, clear, end, help, list, load, new, run, save, stop             |");
        Console.WriteLine("| goto <expr>                                                         |");
        Console.WriteLine("| gosub <expr> ... return                                             |");
        Console.WriteLine("| if <expr> then <statement>                                          |");
        Console.WriteLine("| input [prompt,] <var>                                               |");
        Console.WriteLine("| <var>=<expr>                                                        |");
        Console.WriteLine("| print <expr|string>[,<expr|string>][;]                              |");
        Console.WriteLine("| rem <anystring>                                                     |");
        Console.WriteLine("| Operators: + - * / < <= > >= <> =                                   |");
        Console.WriteLine("| Integer variables a..z, and array @(expr)                           |");
        Console.WriteLine("| Functions: rnd(expr)                                                |");
        Console.WriteLine("+---------------------- Tiny Basic Help ------------------------------+");
    }

    static void GosubStmt()
    {
        _gosubLineStack.Push(_currentLine);
        _gosubTextPosStack.Push(_textPos);
        GotoStmt();
    }

    static void Assign()
    {
        int var = GetVarIndex();
        NextToken();
        Expect("=");
        _vars[var] = Expression(0);
        if (_tracing) Console.WriteLine("*** " + (char)(var + 'a') + " = " + _vars[var]);
    }

    static void ArrayAssign()
    {
        int index = ParenExpr();
        if (_token != "=")
        {
            Console.WriteLine("Array Assign: Expecting '=', found: " + _token);
            _hasErrors = true;
            return;
        }

        NextToken();
        int value = Expression(0);
        _atArray[index] = value;
        if (_tracing) Console.WriteLine("*** @(" + index + ") = " + value);
    }

    static void ForStmt()
    {
        int var = GetVarIndex();
        Assign();
        int forIndex = var;
        _forVar[forIndex] = _vars[var];
        if (_token != "to")
        {
            Console.WriteLine("For: Expecting 'to', found:" + _token);
            _hasErrors = true;
            return;
        }

        NextToken();
        int n = Expression(0);
        _forLimit[forIndex] = n;
        _forLine[forIndex] = _currentLine;
        _forPos[forIndex] = _token == "" ? _textPos : _textPos - 2;
    }

    static void IfStmt()
    {
        if (Expression(0) == 0)
        {
            SkipToEol();
            return;
        }
        if (_token == "then") NextToken();
        if (_tokenType == "number") GotoStmt();
    }

    static void InputStmt()
    {
        int var;
        string st;
        if (_tokenType == "string")
        {
            Console.Write(_token.Substring(1));
            NextToken();
            Expect(",");
        }
        else
        {
            Console.Write("? ");
        }
        var = GetVarIndex();
        NextToken();
        st = Console.ReadLine() ?? "";
        if (string.IsNullOrEmpty(st)) st = "0";
        if (char.IsDigit(st[0])) _vars[var] = int.Parse(st);
        else _vars[var] = st[0];
    }

    static void ListStmt()
    {
        for (int i = 1; i < _program.Length; i++)
        {
            if (!string.IsNullOrEmpty(_program[i])) Console.WriteLine(i + " " + _program[i]);
        }
        Console.WriteLine("");
    }

    static void LoadStmt()
    {
        NewProgram();
        string filename = GetFilename("Load");
        if (string.IsNullOrEmpty(filename)) return;
        using (var reader = new StreamReader(filename))
        {
            int n = 0;
            while (reader.Peek() > 0)
            {
                _program[0] = reader.ReadLine() ?? "";
                InitLex(0);
                if (_tokenType == "number" && _number > 0 && _number <= _program.Length)
                {
                    _program[_number] = _program[0].Substring(_textPos - 1);
                    n = _number;
                }
                else
                {
                    n++;
                    _program[n] = _program[0];
                }
            }
        }
        _currentLine = 0;
    }

    static void NewProgram()
    {
        ClearVars();
        for (int i = 1; i < _program.Length; i++) _program[i] = "";
    }

    static void NextStmt()
    {
        int forIndex = GetVarIndex();
        _forVar[forIndex] = _forVar[forIndex] + 1;
        _vars[forIndex] = _forVar[forIndex];
        if (_tracing) Console.WriteLine("*** " + (forIndex + 'a') + " = " + _vars[forIndex]);
        if (_forVar[forIndex] <= _forLimit[forIndex])
        {
            _currentLine = _forLine[forIndex];
            _textPos = _forPos[forIndex];
            InitLex2();
        }
        else
        {
            NextToken();
        }
    }

    static void PrintStmt()
    {
        int printWidth;
        string junk;
        bool printNl = true;

        while (_token != ":" && _token != "")
        {
            printNl = true;
            printWidth = 0;
            if (Accept("#"))
            {
                if (_number <= 0)
                {
                    Console.WriteLine("Expecting a print width, found:" + _token);
                    return;
                }
                printWidth = _number;
                NextToken();
                if (!Accept(","))
                {
                    Console.WriteLine("Print: Expecting a ',', found:" + _token);
                    return;
                }
            }

            if (_tokenType == "string")
            {
                junk = _token.Substring(1);
                NextToken();
            }
            else
            {
                junk = Expression(0).ToString();
            }

            printWidth = printWidth - junk.Length;
            if (printWidth <= 0) Console.Write(junk);
            else Console.Write(" ".PadRight(printWidth) + junk);

            if (Accept(",") || Accept(";")) printNl = false;
            else break;
        }

        if (printNl) Console.WriteLine("");
    }

    static void ReturnStmt()
    {
        _currentLine = _gosubLineStack.Pop();
        _textPos = _gosubTextPosStack.Pop();
        InitLex2();
    }

    static void RunStmt()
    {
        _timeStart = (DateTime.UtcNow - new DateTime(1970, 1, 1));
        ClearVars();
        InitLex(1);
    }

    static void GotoStmt()
    {
        _number = Expression(0);
        ValidateLineNumber();
        InitLex(_number);
    }

    static void SaveStmt()
    {
        string filename = GetFilename("Save");
        if (string.IsNullOrEmpty(filename)) return;
        using (var writer = new StreamWriter(filename, false))
        {
            for (int i = 1; i < _program.Length; i++)
            {
                if (!string.IsNullOrEmpty(_program[i])) writer.WriteLine(i + " " + _program[i]);
            }
        }
    }

    static string GetFilename(string action)
    {
        string filename;
        if (_tokenType == "string") filename = _token.Substring(1);
        else
        {
            Console.Write(action + ": ");
            filename = Console.ReadLine() ?? "";
        }
        if (string.IsNullOrEmpty(filename)) return "";
        if (!filename.Contains('.')) filename += ".bas";
        return filename;
    }

    static void ValidateLineNumber()
    {
        if (_number <= 0 || _number >= _program.Length)
        {
            Console.WriteLine("Line number out of range");
            _hasErrors = true;
        }
    }

    static void ClearVars()
    {
        for (int i = 0; i < MaxVars; i++) _vars[i] = 0;
        _gosubLineStack.Clear();
        _gosubTextPosStack.Clear();
    }

    static int ParenExpr()
    {
        Expect("(");
        if (_hasErrors) return 0;
        int n = Expression(0);
        Expect(")");
        return n;
    }

    static int Expression(int minPrec)
    {
        int n;

        if (_tokenType == "number") { n = _number; NextToken(); }
        else if (_token == "-") { NextToken(); n = -Expression(7); }
        else if (_token == "+") { NextToken(); n = Expression(7); }
        else if (_token == "not") { NextToken(); n = Expression(3); if (n != 0) n = 1; }
        else if (_token == "abs") { NextToken(); n = Math.Abs(ParenExpr()); }
        else if (_token == "asc") { NextToken(); Expect("("); n = _token[1]; NextToken(); Expect(")"); }
        else if (_token == "rnd" || _token == "irnd") { NextToken(); n = _random.Next(1, ParenExpr()); }
        else if (_token == "sgn") { NextToken(); n = Math.Sign(ParenExpr()); }
        else if (_tokenType == "ident") { n = _vars[GetVarIndex()]; NextToken(); }
        else if (_token == "@") { NextToken(); n = _atArray[ParenExpr()]; }
        else if (_token == "(") { n = ParenExpr(); }
        else
        {
            Console.WriteLine("syntax error: expecting an operand, found: " + _token);
            _hasErrors = true;
            return 0;
        }

        while (true)
        {
            if (minPrec <= 1 && _token == "or") { NextToken(); n = n | Expression(2); }
            else if (minPrec <= 2 && _token == "and") { NextToken(); n = n & Expression(3); }
            else if (minPrec <= 4 && _token == "=") { NextToken(); n = Convert.ToInt32(n == Expression(5)); }
            else if (minPrec <= 4 && _token == "<") { NextToken(); n = Convert.ToInt32(n < Expression(5)); }
            else if (minPrec <= 4 && _token == ">") { NextToken(); n = Convert.ToInt32(n > Expression(5)); }
            else if (minPrec <= 4 && _token == "<>") { NextToken(); n = Convert.ToInt32(n != Expression(5)); }
            else if (minPrec <= 4 && _token == "<=") { NextToken(); n = Convert.ToInt32(n <= Expression(5)); }
            else if (minPrec <= 4 && _token == ">=") { NextToken(); n = Convert.ToInt32(n >= Expression(5)); }
            else if (minPrec <= 5 && _token == "+") { NextToken(); n = n + Expression(6); }
            else if (minPrec <= 5 && _token == "-") { NextToken(); n = n - Expression(6); }
            else if (minPrec <= 6 && _token == "*") { NextToken(); n = n * Expression(7); }
            else if (minPrec <= 6 && (_token == "/" || _token == "\\")) { NextToken(); n = n / Expression(7); }
            else if (minPrec <= 6 && _token == "mod") { NextToken(); n = n % Expression(7); }
            else if (minPrec <= 8 && _token == "^") { NextToken(); n = (int)Math.Pow(n, Expression(9)); }
            else { break; }
        }
        return n;
    }

    static int GetVarIndex()
    {
        if (_tokenType != "ident")
        {
            Console.WriteLine("Not a variable:" + _token);
            _hasErrors = true;
            return 0;
        }
        return _token[0] - 'a';
    }

    static void Expect(string s)
    {
        if (Accept(s)) return;
        Console.WriteLine("(" + _currentLine + ") expecting " + s + " but found " + _token + " =>" + _program[_currentLine]);
        _hasErrors = true;
    }

    static bool Accept(string s)
    {
        if (_token == s)
        {
            NextToken();
            return true;
        }
        return false;
    }

    static void InitLex(int n)
    {
        _currentLine = n;
        _textPos = 1;
        InitLex2();
    }

    static void InitLex2()
    {
        _currentLineText = _program[_currentLine] ?? "";
        _currentChar = " ";
        NextToken();
    }

    static void SkipToEol()
    {
        _token = ""; _tokenType = "";
        _textPos = _currentLineText.Length + 1;
    }

    static void NextToken()
    {
        _token = ""; _tokenType = "";
        for (;;)
        {
            if (_currentChar == "") return;
            if (_currentChar[0] > ' ') break;
            GetChar();
        }

        _token = _currentChar;
        if (char.IsLetter(_token[0]))
        {
            ReadIdent();
            if (_token == "rem") SkipToEol();
        }
        else if (char.IsDigit(_token[0])) ReadInt();
        else if (_token == "'") SkipToEol();
        else if (_token == "\"") ReadStr();
        else
        {
            if ("#()*+,-/:;<=>?@\\^".IndexOf(_token) >= 0)
            {
                _tokenType = "punct";
                GetChar();
                if (_token == "<" || _token == ">")
                {
                    if (_currentChar == "=" || _currentChar == ">")
                    {
                        _token = _token + _currentChar;
                        GetChar();
                    }
                }
            }
            else
            {
                Console.WriteLine("What?" + _currentChar + _currentLineText);
                GetChar();
                _hasErrors = true;
            }
        }
    }

    static void ReadStr()
    {
        _tokenType = "string";
        GetChar();
        while (_currentChar != "\"")
        {
            if (_currentChar == "")
            {
                Console.WriteLine("String not terminated");
                _hasErrors = true;
                return;
            }
            _token = _token + _currentChar;
            GetChar();
        }
        GetChar();
    }

    static void ReadInt()
    {
        _token = ""; _tokenType = "number";
        while (_currentChar != "" && char.IsDigit(_currentChar[0]))
        {
            _token += _currentChar;
            GetChar();
        }
        _number = int.Parse(_token);
    }

    static void ReadIdent()
    {
        _token = ""; _tokenType = "ident";
        while (_currentChar != "" && char.IsLetter(_currentChar[0]))
        {
            _token = _token + _currentChar.ToLower();
            GetChar();
        }
    }

    static void GetChar()
    {
        if (_textPos > _currentLineText.Length)
        {
            _currentChar = "";
            return;
        }
        _currentChar = _currentLineText[_textPos - 1].ToString();
        _textPos++;
    }

}
