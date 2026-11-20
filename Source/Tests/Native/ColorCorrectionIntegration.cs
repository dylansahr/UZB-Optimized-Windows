using System;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using CodeImp.DoomBuilder;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.Rendering;

static unsafe class ColorCorrectionIntegration
{
	const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
	unsafe delegate void Correct(PixelColor* pixels, int count);
	static int passed;
	static object Raw(Type type) { object value = FormatterServices.GetUninitializedObject(type); GC.SuppressFinalize(value); return value; }
	static void Check(bool ok, string text) { if(!ok) throw new Exception(text); passed++; Console.WriteLine("PASS " + text); }
	static byte[] Table(object colors, object settings, int brightness)
	{
		settings.GetType().GetField("imagebrightness", Flags).SetValue(settings, brightness);
		colors.GetType().GetMethod("CreateCorrectionTable", Flags).Invoke(colors, null);
		return (byte[])colors.GetType().GetField("correctiontable", Flags).GetValue(colors);
	}
	static int Main()
	{
		try
		{
			object settings = Raw(typeof(ProgramConfiguration));
			typeof(General).GetField("settings", Flags).SetValue(null, settings);
			object colors = Raw(typeof(General).Assembly.GetType("CodeImp.DoomBuilder.Rendering.ColorCollection", true));
			byte[] neutral = Table(colors, settings, 0);
			Check(Enumerable.Range(0, 256).All(i => neutral[i] == i), "Neutral image brightness preserves every original shade exactly");
			byte[] current = Table(colors, settings, 2);
			int[] carpet = { 228, 237, 246, 255 };
			Check(carpet.Select(i => current[i]).Distinct().Count() == 4, "Default brightness retains all four DCWHITEW carpet shades");
			Check(current[255] == 255 && carpet.Where(i => i < 255).All(i => current[i] < 255), "Pale shades remain distinct from pure white");
			Check(current[64] > 64 && current[128] > 128, "Positive brightness still brightens shadows and midtones");
			for(int level = 1; level <= 10; level++)
			{
				byte[] table = Table(colors, settings, level);
				Check(Enumerable.Range(1, 255).All(i => table[i] >= table[i - 1]) && table[255] == 255,
					"Brightness " + level + " preserves tonal order and the white endpoint");
			}
			byte[] dark = Table(colors, settings, -2);
			Check(Enumerable.Range(0, 256).All(i => dark[i] == (byte)Math.Max(0, i * 0.8f - 10)), "Existing negative-brightness behavior is preserved");
			Table(colors, settings, 2);
			var apply = (Correct)Delegate.CreateDelegate(typeof(Correct), colors, colors.GetType().GetMethod("ApplyColorCorrection", Flags));
			PixelColor[] pixels = carpet.Select(i => new PixelColor(255, (byte)i, (byte)i, (byte)i)).ToArray();
			fixed(PixelColor* start = pixels) apply(start, pixels.Length);
			Check(pixels.Select(p => p.r).Distinct().Count() == 4 && pixels.All(p => p.r == p.g && p.g == p.b && p.a == 255),
				"The real image correction path preserves carpet detail, neutral gray and opacity");
			PixelColor[] alpha = { new PixelColor(0, 255, 246, 237), new PixelColor(128, 228, 237, 246) };
			fixed(PixelColor* start = alpha) apply(start, alpha.Length);
			Check(alpha[0].a == 0 && alpha[1].a == 128, "Color correction preserves transparent and partly transparent pixels");
			Console.WriteLine(passed + " color correction checks passed."); return 0;
		}
		catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
	}
}
