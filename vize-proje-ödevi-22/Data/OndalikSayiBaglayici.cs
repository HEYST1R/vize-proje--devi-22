using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace vize_proje_ödevi_22.Data
{
    public class OndalikSayiBaglayici : IModelBinder
    {
        public Task BindModelAsync(ModelBindingContext baglam)
        {
            var deger = baglam.ValueProvider.GetValue(baglam.ModelName);
            if (deger == ValueProviderResult.None)
                return Task.CompletedTask;

            baglam.ModelState.SetModelValue(baglam.ModelName, deger);
            var metin = deger.FirstValue?.Trim();

            if (string.IsNullOrEmpty(metin))
                return Task.CompletedTask;

            int sonNokta = metin.LastIndexOf('.');
            int sonVirgul = metin.LastIndexOf(',');
            if (sonNokta >= 0 && sonVirgul >= 0)
            {
                metin = sonVirgul > sonNokta
                    ? metin.Replace(".", "").Replace(',', '.')
                    : metin.Replace(",", "");
            }
            else
            {
                metin = metin.Replace(',', '.');
            }

            if (decimal.TryParse(metin, NumberStyles.Number, CultureInfo.InvariantCulture, out var sonuc))
                baglam.Result = ModelBindingResult.Success(sonuc);
            else
                baglam.ModelState.TryAddModelError(baglam.ModelName, "Geçerli bir sayı giriniz.");

            return Task.CompletedTask;
        }
    }

    public class OndalikSayiBaglayiciSaglayici : IModelBinderProvider
    {
        public IModelBinder? GetBinder(ModelBinderProviderContext baglam)
        {
            var tip = baglam.Metadata.ModelType;
            return tip == typeof(decimal) || tip == typeof(decimal?) ? new OndalikSayiBaglayici() : null;
        }
    }
}