using Microsoft.CodeAnalysis;
using Moq;
using NetPad.Apps.Scripts;
using NetPad.Data;
using NetPad.DotNet;
using NetPad.Exceptions;
using NetPad.Scripts;

namespace NetPad.Apps.Common.Tests.Scripts;

public class ScriptSerializerTests
{
    private const string MultiLineConfig =
        """
        {
          "config": {
            "kind": "Expression",
            "targetFrameworkVersion": "DotNet8"
          }
        }
        """;

    private static readonly Guid _id = Guid.Parse("3f2b6c1e-8d4a-4b7e-9c2f-1a5d6e7f8091");

    [Fact]
    public async Task Serialize_Then_Deserialize_Keeps_Id_Config_And_Code()
    {
        var config = new ScriptConfig(
            ScriptKind.Expression,
            DotNetFrameworkVersion.DotNet8,
            namespaces: ["System.Text"],
            optimizationLevel: OptimizationLevel.Release,
            useAspNet: true);
        var script = new Script(_id, "Original", config, "var x = 1;\nConsole.WriteLine(x);\n");

        var result = await DeserializeAsync(ScriptSerializer.Serialize(script));

        Assert.Equal(script.Id, result.Id);
        Assert.Equal("Test", result.Name);
        Assert.Equal(script.Code, result.Code);
        Assert.Equal(ScriptKind.Expression, result.Config.Kind);
        Assert.Equal(DotNetFrameworkVersion.DotNet8, result.Config.TargetFrameworkVersion);
        Assert.Equal(OptimizationLevel.Release, result.Config.OptimizationLevel);
        Assert.True(result.Config.UseAspNet);
        Assert.Equal(["System.Text"], result.Config.Namespaces);
    }

    [Fact]
    public async Task Deserialize_Reads_Crlf_File_And_Keeps_Crlf_In_Code()
    {
        var data = $"{_id}\r\n{{\"config\":{{\"kind\":\"Expression\"}}}}\r\n#Code\r\nvar x = 1;\r\nx.Dump();";

        var result = await DeserializeAsync(data);

        Assert.Equal(_id, result.Id);
        Assert.Equal(ScriptKind.Expression, result.Config.Kind);
        Assert.Equal("var x = 1;\r\nx.Dump();", result.Code);
    }

    [Fact]
    public async Task Deserialize_Reads_Config_Spanning_Several_Lines()
    {
        var data = $"{_id}\n{MultiLineConfig}\n#Code\nx.Dump();";

        var result = await DeserializeAsync(data);

        Assert.Equal(ScriptKind.Expression, result.Config.Kind);
        Assert.Equal(DotNetFrameworkVersion.DotNet8, result.Config.TargetFrameworkVersion);
        Assert.Equal("x.Dump();", result.Code);
    }

    [Theory]
    [InlineData("#Code")]
    [InlineData("#Code\n")]
    public async Task Deserialize_Gives_Empty_Code_When_Code_Marker_Is_Last_Line(string ending)
    {
        var result = await DeserializeAsync($"{_id}\n{{}}\n{ending}");

        Assert.Equal(string.Empty, result.Code);
    }

    [Theory]
    [InlineData("", "Invalid or non-existent ID.")]
    [InlineData("not-a-guid\n{}\n#Code\n", "Invalid or non-existent ID.")]
    [InlineData("00000000-0000-0000-0000-000000000000\n{}\n#Code\n", "Invalid or non-existent ID.")]
    [InlineData("<id>\n{}\nx.Dump();", "The script is missing #Code identifier.")]
    [InlineData("<id>\n  \n#Code\nx.Dump();", "The script is missing its config data.")]
    [InlineData("<id>\n#Code\nx.Dump();", "The script is missing its config data.")]
    [InlineData("<id>\nnull\n#Code\n", "Could not deserialize config data")]
    [InlineData("<id>\nnot json\n#Code\n", "Could not deserialize config data: ")]
    [InlineData("<id>\n{\"config\":{\"references\":[{\"discriminator\":\"Unknown\"}]}}\n#Code\n", "Could not deserialize config data: ")]
    [InlineData("<id>\n{\"config\":{\"references\":[{}]}}\n#Code\n", "Could not deserialize config data: ")]
    public async Task Deserialize_Throws_InvalidScriptFormatException_For_Bad_Header(string data, string expectedMessage)
    {
        var ex = await Assert.ThrowsAsync<InvalidScriptFormatException>(
            () => DeserializeAsync(data.Replace("<id>", _id.ToString())));

        Assert.StartsWith(expectedMessage, ex.Message);
        Assert.Equal("Test", ex.ScriptName);
    }

    [Fact]
    public void ReadHeader_Keeps_Json_Error_As_Inner_Exception()
    {
        using var reader = new StringReader($"{_id}\nnot json\n#Code\n");

        var ex = Assert.Throws<InvalidScriptFormatException>(() => ScriptSerializer.ReadHeader("Test", reader));

        Assert.IsAssignableFrom<System.Text.Json.JsonException>(ex.InnerException);
    }

    [Fact]
    public void ReadHeader_Stops_After_Code_Marker_Line()
    {
        using var reader = new StringReader($"{_id}\n{MultiLineConfig}\n#Code\nfirst line\n#Code\nlast line");

        var header = ScriptSerializer.ReadHeader("Test", reader);

        Assert.Equal(_id, header.Id);
        Assert.Equal(ScriptKind.Expression, header.Data.Config.Kind);
        Assert.Equal("first line\n#Code\nlast line", reader.ReadToEnd());
    }

    [Fact]
    public void ReadId_Returns_Null_For_Empty_Guid()
    {
        using var reader = new StringReader($"{Guid.Empty}\n{{}}\n#Code\n");

        Assert.Null(ScriptSerializer.ReadId(reader));
    }

    private static Task<Script> DeserializeAsync(string data) =>
        ScriptSerializer.DeserializeAsync(
            "Test",
            data,
            new Mock<IDataConnectionRepository>().Object,
            new Mock<IDotNetInfo>().Object);
}
