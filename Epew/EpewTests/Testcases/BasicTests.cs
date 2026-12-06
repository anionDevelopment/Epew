using GRYLibrary.Core.Misc;
using Epew.Core.Helper;
using Epew.Core.Runner;
using GRYLibrary.Core.APIServer.Services.Interfaces;
using GRYLibrary.Core.Logging.GRYLogger;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using System;
using System.IO;
using System.Text;

namespace Epew.Tests.Testcases
{
    [TestClass]
    public class BasicTests
    {
        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void Echo()
        {
            // arrange
            string output = "test";
            string[] arguments = new string[] { "--Program", "echo", "--Argument", output };
            ProgramStarter pe = new ProgramStarter();

            // act
            int result = pe.Main(arguments);

            // assert
            Assert.AreEqual(0, result);
            Assert.IsNotNull(pe.Result);
            Assert.IsTrue(pe.Result is RunWithArgumentsFromCLI);
            RunWithArgumentsFromCLI resultRunner = (RunWithArgumentsFromCLI)pe.Result;
            Assert.AreEqual(0, resultRunner._ExternalProgramExecutor.ExitCode);
            Assert.AreEqual(1, resultRunner._ExternalProgramExecutor.AllStdOutLines.Length);
            Assert.AreEqual(output, resultRunner._ExternalProgramExecutor.AllStdOutLines[0]);
            Assert.AreEqual(0, resultRunner._ExternalProgramExecutor.AllStdErrLines.Length);
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void EchoWritesLogFileWhenDashFSwitchIsSet()
        {
            // arrange
            string logFilePath = Path.Combine(Path.GetTempPath(), $"epew-logfile-switch-test-{Guid.NewGuid():N}.log");
            string output = "log-switch-test";
            string[] arguments = new string[]
            {
                "--Program", "echo",
                "--Argument", output,
                "-f", logFilePath,
                "-v", "Full",
                "-g", "true",
            };
            ProgramStarter pe = new ProgramStarter();

            try
            {
                // act
                int result = pe.Main(arguments);

                // assert
                Assert.AreEqual(0, result);
                Assert.IsNotNull(pe.Result);
                Assert.IsTrue(pe.Result is RunWithArgumentsFromCLI);
                Assert.IsTrue(File.Exists(logFilePath),
                    $"The -f switch (LogFile) does not appear to be applied: expected log file '{logFilePath}' was not created.");
                string logContent = File.ReadAllText(logFilePath);
                Assert.IsFalse(string.IsNullOrWhiteSpace(logContent),
                    $"The -f switch (LogFile) appears to be ignored: log file '{logFilePath}' exists but is empty.");
                StringAssert.Contains(logContent, output,
                    $"The -f switch (LogFile) appears to be ignored: log file does not contain the expected program output '{output}'. Actual content: '{logContent}'.");
            }
            finally
            {
                if(File.Exists(logFilePath))
                {
                    File.Delete(logFilePath);
                }
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void EchoWritesLogFileWhenDashFSwitchIsSetWithRelativePath()
        {
            // arrange
            string relativeLogFileName = $"epew-logfile-switch-test-{Guid.NewGuid():N}.log";
            string expectedAbsoluteLogFilePath = Path.Combine(Directory.GetCurrentDirectory(), relativeLogFileName);
            string output = "log-switch-relative-test";
            string[] arguments = new string[]
            {
                "--Program", "echo",
                "--Argument", output,
                "-f", relativeLogFileName,
                "-v", "Full",
                "-g", "true",
            };
            ProgramStarter pe = new ProgramStarter();

            try
            {
                // act
                int result = pe.Main(arguments);

                // assert
                Assert.AreEqual(0, result);
                Assert.IsNotNull(pe.Result);
                Assert.IsTrue(pe.Result is RunWithArgumentsFromCLI);
                Assert.IsTrue(File.Exists(expectedAbsoluteLogFilePath),
                    $"The -f switch (LogFile) does not appear to be applied for a relative path: expected log file '{expectedAbsoluteLogFilePath}' (resolved from relative '{relativeLogFileName}' against CWD) was not created.");
                string logContent = File.ReadAllText(expectedAbsoluteLogFilePath);
                Assert.IsFalse(string.IsNullOrWhiteSpace(logContent),
                    $"The -f switch (LogFile) appears to be ignored for a relative path: log file '{expectedAbsoluteLogFilePath}' exists but is empty.");
                StringAssert.Contains(logContent, output,
                    $"The -f switch (LogFile) appears to be ignored for a relative path: log file does not contain the expected program output '{output}'. Actual content: '{logContent}'.");
            }
            finally
            {
                if(File.Exists(expectedAbsoluteLogFilePath))
                {
                    File.Delete(expectedAbsoluteLogFilePath);
                }
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void ArgumentIsBase64EncodedDecodesArgumentBeforeExecution()
        {
            // arrange
            string output = "base64-decoded-output";
            string base64Argument = Convert.ToBase64String(new UTF8Encoding(false).GetBytes(output));
            string[] arguments = new string[] { "--Program", "echo", "--Argument", base64Argument, "--ArgumentIsBase64Encoded", "true" };
            ProgramStarter pe = new ProgramStarter();

            // act
            int result = pe.Main(arguments);

            // assert
            Assert.AreEqual(0, result);
            Assert.IsTrue(pe.Result is RunWithArgumentsFromCLI);
            RunWithArgumentsFromCLI resultRunner = (RunWithArgumentsFromCLI)pe.Result;
            Assert.AreEqual(1, resultRunner._ExternalProgramExecutor.AllStdOutLines.Length);
            Assert.AreEqual(output, resultRunner._ExternalProgramExecutor.AllStdOutLines[0]);
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void InvalidBase64ArgumentReturnsNoProgramExecutedExitCodeInsteadOfCrashing()
        {
            // arrange
            string[] arguments = new string[] { "--Program", "echo", "--Argument", "%%%not-valid-base64%%%", "--ArgumentIsBase64Encoded", "true" };
            ProgramStarter pe = new ProgramStarter();

            // act
            int result = pe.Main(arguments);

            // assert
            Assert.AreEqual(RunWithArgumentsFromCLI.ExitCodeNoProgramExecuted, result);
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void NonExistentWorkingdirectoryReturnsNoProgramExecutedExitCode()
        {
            // arrange
            string nonExistentWorkingDirectory = Path.Combine(Path.GetTempPath(), $"epew-nonexistent-workingdirectory-{Guid.NewGuid():N}");
            string[] arguments = new string[] { "--Program", "echo", "--Argument", "test", "--Workingdirectory", nonExistentWorkingDirectory };
            ProgramStarter pe = new ProgramStarter();

            // act
            int result = pe.Main(arguments);

            // assert
            Assert.AreEqual(RunWithArgumentsFromCLI.ExitCodeNoProgramExecuted, result);
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void MissingRequiredProgramArgumentReturnsParsingErrorExitCode()
        {
            // arrange
            string[] arguments = new string[] { "--Argument", "test" };
            ProgramStarter pe = new ProgramStarter();

            // act
            int result = pe.Main(arguments);

            // assert
            Assert.AreEqual(ProgramStarter.ExitCodeParsingError, result);
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void RunFileVerbExecutesTheProgramSpecifiedInTheArgumentsFile()
        {
            // arrange
            string argumentsFilePath = Path.Combine(Path.GetTempPath(), $"epew-runfile-test-{Guid.NewGuid():N}.txt");
            File.WriteAllText(argumentsFilePath, "--Program echo --Argument runfile-verb-test-output");
            string[] arguments = new string[] { "RunFile", "--File", argumentsFilePath };
            ProgramStarter pe = new ProgramStarter();

            try
            {
                // act
                int result = pe.Main(arguments);

                // assert
                Assert.AreEqual(0, result);
                Assert.IsNotNull(pe.Result);
                Assert.IsTrue(pe.Result is RunWithArgumentsFromFile);
            }
            finally
            {
                if(File.Exists(argumentsFilePath))
                {
                    File.Delete(argumentsFilePath);
                }
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void MainWithoutArgumentsReturnsZeroWithoutExecutingAVerb()
        {
            // arrange
            string[] arguments = new string[] { };
            ProgramStarter pe = new ProgramStarter();

            // act
            int result = pe.Main(arguments);

            // assert
            Assert.AreEqual(0, result);
            Assert.IsNull(pe.Result,
                "Running Epew without arguments must only print the basic help and must not execute any verb, so no runner is expected to be published as result.");
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void EchoWritesStdOutToFileWhenDashOSwitchIsSet()
        {
            // arrange
            string stdOutFilePath = Path.Combine(Path.GetTempPath(), $"epew-stdout-switch-test-{Guid.NewGuid():N}.txt");
            string output = "stdout-switch-test";
            string[] arguments = new string[] { "--Program", "echo", "--Argument", output, "-o", stdOutFilePath };
            ProgramStarter pe = new ProgramStarter();

            try
            {
                // act
                int result = pe.Main(arguments);

                // assert
                Assert.AreEqual(0, result);
                Assert.IsTrue(File.Exists(stdOutFilePath),
                    $"The -o switch (StdOutFile) does not appear to be applied: expected file '{stdOutFilePath}' was not created.");
                string stdOutContent = File.ReadAllText(stdOutFilePath);
                StringAssert.Contains(stdOutContent, output,
                    $"The -o switch (StdOutFile) appears to be ignored: file does not contain the expected program output '{output}'. Actual content: '{stdOutContent}'.");
            }
            finally
            {
                if(File.Exists(stdOutFilePath))
                {
                    File.Delete(stdOutFilePath);
                }
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void EchoWritesStdOutToFileExactlyOnceWhenDashOSwitchIsSet()
        {
            // arrange
            // Since the standard-output is written line-by-line while the program is still running (live) and the file
            // is only ensured to exist afterwards, each line must appear exactly once and must not be written a second
            // time at the end of the execution.
            string stdOutFilePath = Path.Combine(Path.GetTempPath(), $"epew-stdout-exactlyonce-test-{Guid.NewGuid():N}.txt");
            string output = "stdout-exactly-once-test";
            string[] arguments = new string[] { "--Program", "echo", "--Argument", output, "-o", stdOutFilePath };
            ProgramStarter pe = new ProgramStarter();

            try
            {
                // act
                int result = pe.Main(arguments);

                // assert
                Assert.AreEqual(0, result);
                Assert.IsTrue(File.Exists(stdOutFilePath),
                    $"The -o switch (StdOutFile) does not appear to be applied: expected file '{stdOutFilePath}' was not created.");
                string[] nonEmptyLines = Array.FindAll(File.ReadAllLines(stdOutFilePath, new UTF8Encoding(false)), line => !string.IsNullOrWhiteSpace(line));
                CollectionAssert.AreEqual(new string[] { output }, nonEmptyLines,
                    $"The -o switch (StdOutFile) must contain each standard-output-line exactly once. Actual non-empty lines: '{string.Join("|", nonEmptyLines)}'.");
            }
            finally
            {
                if(File.Exists(stdOutFilePath))
                {
                    File.Delete(stdOutFilePath);
                }
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void EchoWritesExitCodeToFileWhenDashXSwitchIsSet()
        {
            // arrange
            string exitCodeFilePath = Path.Combine(Path.GetTempPath(), $"epew-exitcode-switch-test-{Guid.NewGuid():N}.txt");
            string[] arguments = new string[] { "--Program", "echo", "--Argument", "exitcode-switch-test", "-x", exitCodeFilePath };
            ProgramStarter pe = new ProgramStarter();

            try
            {
                // act
                int result = pe.Main(arguments);

                // assert
                Assert.AreEqual(0, result);
                Assert.IsTrue(File.Exists(exitCodeFilePath),
                    $"The -x switch (ExitCodeFile) does not appear to be applied: expected file '{exitCodeFilePath}' was not created.");
                string exitCodeContent = File.ReadAllText(exitCodeFilePath).Trim();
                Assert.AreEqual(result.ToString(), exitCodeContent,
                    $"The -x switch (ExitCodeFile) must contain the exitcode of the executed program. Expected '{result}' but file contained '{exitCodeContent}'.");
            }
            finally
            {
                if(File.Exists(exitCodeFilePath))
                {
                    File.Delete(exitCodeFilePath);
                }
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void EchoWithTimestampUTC()
        {
            // arrange
            TextWriter originalOut = System.Console.Out;
            StringWriter stringWriter = new StringWriter();
            System.Console.SetOut(stringWriter);
            string output = "test2";
            DateTimeOffset testDateTime = new System.DateTimeOffset(2025, 10, 19, 00, 25, 04, TimeSpan.FromHours(2));
            GRYLog log = GRYLog.Create();
            RunWithArgumentsFromCLI pe = new RunWithArgumentsFromCLI(new ProgramStarter(log), new Core.Verbs.RunCLI()
            {
                Program = "echo",
                Argument = output,
                AddLogOverhead = true,
                Verbosity = GRYLibrary.Core.ExecutePrograms.Verbosity.Full,
            });
            Mock<ITimeService> timeServiceMock = new Mock<ITimeService>(MockBehavior.Strict);
            timeServiceMock.Setup(t => t.GetCurrentLocalTimeAsDateTimeOffset()).Returns(testDateTime);
            log._TimeService = timeServiceMock.Object;

            try
            {
                // act
                int result = pe.Run();

                // assert
                Assert.AreEqual(0, result);
                string content = stringWriter.ToString().Replace("\n", string.Empty).Replace("\r", string.Empty);
                Assert.AreEqual($"[2025-10-19T00:25:04+02:00] [Information] {output}", content);
            }
            finally
            {
                System.Console.SetOut(originalOut);
            }
        }
    }
}