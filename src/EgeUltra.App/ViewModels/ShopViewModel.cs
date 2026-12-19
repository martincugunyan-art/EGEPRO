using EgeUltra.Core.Abstractions;

namespace EgeUltra.App.ViewModels;

public sealed class ShopViewModel : ViewModelBase
{
    private readonly IShopService _shop;
    private readonly MainViewModel _main;
    private IReadOnlyList<ShopItemView> _items = Array.Empty<ShopItemView>();
    private int _balance;
    private string _equippedBadge = string.Empty;

    public ShopViewModel(IShopService shop, MainViewModel main)
    {
        _shop = shop;
        _main = main;
        RefreshCommand = SafeCommand(() => LoadAsync());
        SelectCommand = new RelayCommand<ShopItemView>(item => _ = RunSafeAsync(() => SelectAsync(item)));
    }

    public IReadOnlyList<ShopItemView> Items { get => _items; private set => SetProperty(ref _items, value); }
    public int Balance { get => _balance; private set { if (SetProperty(ref _balance, value)) OnPropertyChanged(nameof(BalanceText)); } }
    public string BalanceText => $"Баланс: {Balance} монет";
    public string EquippedBadge { get => _equippedBadge; private set { if (SetProperty(ref _equippedBadge, value)) OnPropertyChanged(nameof(EquippedText)); } }
    public string EquippedText => string.IsNullOrEmpty(EquippedBadge) ? "Бейдж не выбран" : $"Экипирован бейдж: {EquippedBadge}";
    public AsyncRelayCommand RefreshCommand { get; }
    public RelayCommand<ShopItemView> SelectCommand { get; }

    public override async Task OnNavigatedAsync(object? parameter, CancellationToken cancellationToken = default) =>
        await RunSafeAsync(() => LoadAsync(cancellationToken));

    private async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        var wallet = await _shop.GetWalletAsync(_main.ProfileId, cancellationToken);
        Balance = wallet.Balance;
        Items = wallet.Items;
        EquippedBadge = wallet.EquippedBadge;
    }

    private async Task SelectAsync(ShopItemView? item)
    {
        if (item is null || item.Equipped) return;
        var result = item.Owned
            ? await _shop.EquipAsync(_main.ProfileId, item.Item.Id)
            : await _shop.PurchaseAsync(_main.ProfileId, item.Item.Id);
        StatusMessage = result.Message;
        await LoadAsync();
        await _main.RefreshProfileAsync();
    }
}
