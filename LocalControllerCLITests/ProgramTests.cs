/*
 * Copyright (c) 2014-2026 GraphDefined GmbH <achim.friedland@graphdefined.com>
 * This file is part of LocalControllerCLI <https://github.com/OpenChargingCloud/LocalControllerCLI>
 *
 * Licensed under the Affero GPL license, Version 3.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *     http://www.gnu.org/licenses/agpl.html
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

#region Usings

using System.Net.Sockets;

using NUnit.Framework;

using org.GraphDefined.Vanaheimr.Hermod;

using cloud.charging.open.protocols.WWCP.Node;
using cloud.charging.open.protocols.WWCP.Node.Configuration;
using cloud.charging.open.protocols.WWCP.Node.SecureShell;
using cloud.charging.open.protocols.WWCP.Node.TestKit;

using LC = cloud.charging.open.LocalController.LocalController;

#endregion

namespace cloud.charging.open.LocalController.CLI.Tests
{

    [TestFixture]
    public class ProgramTests
    {

        #region Usage

        [Test]
        public void Usage_DescribesLocalControllerCLI()
        {

            Assert.That(Program.Usage.Program,           Is.EqualTo("LocalControllerCLI"));
            Assert.That(Program.Usage.Kind,              Is.EqualTo(LC.LocalControllerKind));
            Assert.That(Program.Usage.DefaultPort,       Is.EqualTo(LC.DefaultHTTPPort));
            Assert.That(Program.Usage.FrontendSources,   Is.EqualTo("libs/LocalController/LocalController/Frontend"));
            Assert.That(Program.Usage.ConfigurationSays, Does.Contain(WWCPConfigFile.DefaultFileName));
            Assert.That(Program.Usage.CertificateKinds,  Is.EqualTo(LC.CertificateKinds));

        }

        #endregion

        #region WhatToDoAbout

        [Test]
        public void WhatToDoAbout_StationServerPort_NamesWebSocketServerSection()
        {

            var problem = new PortUnavailableException(
                              IPPort.Parse(2351),
                              new SocketException((Int32) SocketError.AddressAlreadyInUse),
                              LC.StationServerPort
                          );

            var hint = Program.WhatToDoAbout(problem);

            Assert.That(hint, Is.Not.Null);
            Assert.That(hint, Does.Contain("\"webSocketServer\""));
            Assert.That(hint, Does.Not.Contain("\"ocppServer\""));

        }

        [Test]
        public void WhatToDoAbout_WebInterfacePort_ReturnsNull()
        {

            var problem = new PortUnavailableException(
                              IPPort.Parse(2350),
                              new SocketException((Int32) SocketError.AddressAlreadyInUse),
                              NodePort.WebInterface
                          );

            Assert.That(Program.WhatToDoAbout(problem), Is.Null);

        }

        #endregion

        #region Main argument handling

        [Test]
        public async Task Main_Help_ReturnsZero()
        {

            var originalOut = Console.Out;
            using var writer = new StringWriter();
            Console.SetOut(writer);

            try
            {
                var exitCode = await Program.Main(["--help"]);

                Assert.That(exitCode,         Is.EqualTo(0));
                Assert.That(writer.ToString(), Does.Contain("LocalControllerCLI"));
                Assert.That(writer.ToString(), Does.Contain(LC.DefaultHTTPPort.ToString()));
            }
            finally
            {
                Console.SetOut(originalOut);
            }

        }

        [Test]
        public async Task Main_UnknownArgument_ReturnsNonZero()
        {

            var originalErr = Console.Error;
            using var writer = new StringWriter();
            Console.SetError(writer);

            try
            {
                var exitCode = await Program.Main(["--definitely-not-a-valid-switch"]);

                Assert.That(exitCode,          Is.Not.EqualTo(0));
                Assert.That(writer.ToString(), Does.Contain("--definitely-not-a-valid-switch"));
            }
            finally
            {
                Console.SetError(originalErr);
            }

        }

        #endregion

        #region KeyPins and OverSSH

        [Test]
        public async Task KeyPins_And_OverSSH_AreEmpty_WhenStationServerIsOff()
        {

            var dir = Path.Combine(Path.GetTempPath(), "lc-cli-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);

            try
            {

                var configPath = Path.Combine(dir, "configuration.json");
                await File.WriteAllTextAsync(configPath, """
                {
                  "nts": { "groups": { "legal": { "enabled": false } } },
                  "webSocketServer": { "enabled": false, "ssh": { "enabled": false } }
                }
                """);

                await using var controller = new LC(
                    HTTPPort:       TestPorts.Free(),
                    AccountsPath:   Path.Combine(dir, "accounts"),
                    ConfigFile:     new WWCPConfigFile(configPath),
                    LogToConsole:   false,
                    BridgeDebugLog: false,
                    SSH:            new SSHSettings(Enabled: false)
                );

                Assert.That(Program.KeyPins(controller), Is.Empty);
                Assert.That(Program.OverSSH(controller), Is.Empty);

            }
            finally
            {
                if (Directory.Exists(dir))
                    Directory.Delete(dir, recursive: true);
            }

        }

        [Test]
        public async Task OverSSH_WarnsWhenOCPPOverSSHIsOn_AndSSHServerIsOff()
        {

            var dir = Path.Combine(Path.GetTempPath(), "lc-cli-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);

            try
            {

                var configPath = Path.Combine(dir, "configuration.json");
                var wsPort     = TestPorts.Free();
                await File.WriteAllTextAsync(configPath, $$"""
                {
                  "nts": { "groups": { "legal": { "enabled": false } } },
                  "webSocketServer": {
                    "enabled": true,
                    "port": {{wsPort}},
                    "ssh": { "enabled": true }
                  }
                }
                """);

                await using var controller = new LC(
                    HTTPPort:       TestPorts.Free(),
                    AccountsPath:   Path.Combine(dir, "accounts"),
                    ConfigFile:     new WWCPConfigFile(configPath),
                    LogToConsole:   false,
                    BridgeDebugLog: false,
                    SSH:            new SSHSettings(Enabled: false)
                );

                await controller.Start();

                Assert.That(Program.OverSSH(controller), Does.Contain("SSH server is off"));

            }
            finally
            {
                if (Directory.Exists(dir))
                    Directory.Delete(dir, recursive: true);
            }

        }

        [Test]
        public async Task OverSSH_ListsURLAndSubsystem_WhenBothAreOn()
        {

            var dir = Path.Combine(Path.GetTempPath(), "lc-cli-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);

            try
            {

                var configPath = Path.Combine(dir, "configuration.json");
                var wsPort     = TestPorts.Free();
                var sshPort    = TestPorts.Free();
                await File.WriteAllTextAsync(configPath, $$"""
                {
                  "nts": { "groups": { "legal": { "enabled": false } } },
                  "webSocketServer": {
                    "enabled": true,
                    "port": {{wsPort}},
                    "ssh": { "enabled": true }
                  }
                }
                """);

                await using var controller = new LC(
                    HTTPPort:       TestPorts.Free(),
                    AccountsPath:   Path.Combine(dir, "accounts"),
                    ConfigFile:     new WWCPConfigFile(configPath),
                    LogToConsole:   false,
                    BridgeDebugLog: false,
                    SSH:            new SSHSettings(Enabled: true, Port: sshPort)
                );

                await controller.Start();

                var overSSH = Program.OverSSH(controller);
                Assert.That(overSSH, Does.Contain($"ssh://127.0.0.1:{sshPort}"));
                Assert.That(overSSH, Does.Contain("subsystem ocpp@open.charging.cloud, 0 with an SSH key"));

            }
            finally
            {
                if (Directory.Exists(dir))
                    Directory.Delete(dir, recursive: true);
            }

        }

        #endregion

    }

}
