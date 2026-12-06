using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;

namespace ZooDesk;

public partial class Form1 : Form
{

    private readonly HttpClient _http = new()
    {
        BaseAddress = new Uri("http://localhost:5201/"),
        Timeout = TimeSpan.FromSeconds(10),
    };


    private CancellationTokenSource? _loadCts;

    public Form1()
    {
        InitializeComponent();
        SetupHelp();
        SetBusy(false);
    }



    private async Task<List<Product>> LoadProductsAsync(
        CancellationToken cancellationToken)
    {

        await Task.Delay(2000, cancellationToken);

        List<Product>? items =
            await _http.GetFromJsonAsync<List<Product>>(
                "api/products", cancellationToken);
        return items ?? new List<Product>();
    }

    private async void loadButton_Click(object sender, EventArgs e)
    {
        using var cts = new CancellationTokenSource();
        _loadCts = cts;
        SetBusy(true, "Загрузка...");

        try
        {
            List<Product> items = await LoadProductsAsync(cts.Token);
            productsGrid.DataSource = items;
            SetupGridHeaders();
            statusLabel.Text = $"Загружено записей: {items.Count}";
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            statusLabel.Text = "Загрузка отменена пользователем";
        }
        catch (TaskCanceledException)
        {
            statusLabel.Text = "Сервер не ответил вовремя";
            ShowWarning("Сервер не ответил за 10 секунд. Попробуйте позже.");
        }
        catch (HttpRequestException ex)
        {
            statusLabel.Text = "Нет связи с сервером";
            ShowWarning("Нет связи с сервером. Проверьте, запущен ли " +
                "сервис." + Environment.NewLine + ex.Message);
        }
        finally
        {
            _loadCts = null;
            SetBusy(false);
        }
    }



    private void cancelButton_Click(object sender, EventArgs e)
    {
        _loadCts?.Cancel();
    }



    private void syncLoadButton_Click(object sender, EventArgs e)
    {
        statusLabel.Text = "Синхронная загрузка...";
        List<Product> items =
            LoadProductsAsync(CancellationToken.None).Result;
        productsGrid.DataSource = items;  
    }



    private async void addButton_Click(object sender, EventArgs e)
    {
        errorProvider.Clear();   

        if (string.IsNullOrWhiteSpace(nameTextBox.Text))
        {
            errorProvider.SetError(nameTextBox, "Укажите название");
            nameTextBox.Focus();
            return;
        }

        var request = new
        {
            Name = nameTextBox.Text.Trim(),
            Category = categoryTextBox.Text.Trim(),
            Price = priceNumeric.Value,
            Stock = (int)stockNumeric.Value,
        };

        bool added = false;
        SetBusy(true, "Сохранение...");

        try
        {
            HttpResponseMessage response =
                await _http.PostAsJsonAsync("api/products", request);

            if (response.IsSuccessStatusCode)
            {
                Product? created =
                    await response.Content.ReadFromJsonAsync<Product>();
                statusLabel.Text = $"Добавлен товар № {created?.Id}";
                nameTextBox.Clear();
                categoryTextBox.Clear();
                added = true;
            }
            else if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                statusLabel.Text = "Данные не прошли проверку";
                ValidationProblem? problem = await response.Content
                    .ReadFromJsonAsync<ValidationProblem>();
                ShowFieldErrors(problem);
                ShowWarning(FormatValidationErrors(problem));
            }
            else if (response.StatusCode == HttpStatusCode.Conflict)
            {
         
                statusLabel.Text = "Операция не выполнена";
                ShowWarning(await response.Content.ReadAsStringAsync());
            }
            else
            {
                int code = (int)response.StatusCode;
                statusLabel.Text = $"Ошибка сервера: {code}";
                ShowWarning("Сервер не смог сохранить данные. " +
                    "Попробуйте позже.");
            }
        }
        catch (TaskCanceledException)
        {
            statusLabel.Text = "Сервер не ответил вовремя";
            ShowWarning("Сервер не ответил за 10 секунд. Попробуйте позже.");
        }
        catch (HttpRequestException ex)
        {
            statusLabel.Text = "Нет связи с сервером";
            ShowWarning("Нет связи с сервером. Проверьте, запущен ли " +
                "сервис." + Environment.NewLine + ex.Message);
        }
        finally
        {
            SetBusy(false);
        }

        if (added)
            loadButton.PerformClick();   
    }

    private async void deleteButton_Click(object sender, EventArgs e)
    {
        if (productsGrid.CurrentRow?.DataBoundItem is not Product selected)
        {
            ShowWarning("Выберите товар в таблице.");
            return;
        }

        DialogResult answer = MessageBox.Show(
            $"Удалить товар «{selected.Name}»?", "Зоомагазин «Карась»",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes)
            return;

        bool deleted = false;
        SetBusy(true, "Удаление...");

        try
        {
            HttpResponseMessage response =
                await _http.DeleteAsync($"api/products/{selected.Id}");

            if (response.StatusCode == HttpStatusCode.NoContent)
            {
                statusLabel.Text = $"Удалён товар № {selected.Id}";
                deleted = true;
            }
            else if (response.StatusCode == HttpStatusCode.NotFound)
            {
                statusLabel.Text = "Товар уже удалён";
                ShowWarning("Такого товара уже нет на сервере.");
                deleted = true;   
            }
            else
            {
                int code = (int)response.StatusCode;
                statusLabel.Text = $"Ошибка сервера: {code}";
                ShowWarning("Сервер не смог удалить товар. " +
                    "Попробуйте позже.");
            }
        }
        catch (TaskCanceledException)
        {
            statusLabel.Text = "Сервер не ответил вовремя";
            ShowWarning("Сервер не ответил за 10 секунд. Попробуйте позже.");
        }
        catch (HttpRequestException ex)
        {
            statusLabel.Text = "Нет связи с сервером";
            ShowWarning("Нет связи с сервером. Проверьте, запущен ли " +
                "сервис." + Environment.NewLine + ex.Message);
        }
        finally
        {
            SetBusy(false);
        }

        if (deleted)
            loadButton.PerformClick();  
    }



    private void SetupHelp()
    {
    
        toolTip.SetToolTip(loadButton,
            "Получить с сервера актуальный список товаров");
        toolTip.SetToolTip(cancelButton,
            "Прервать загрузку, если сервер долго не отвечает");
        toolTip.SetToolTip(syncLoadButton,
            "Учебный эксперимент: окно зависнет. Не нажимайте при работе!");
        toolTip.SetToolTip(deleteButton,
            "Удалить товар, выбранный в таблице (с подтверждением)");
        toolTip.SetToolTip(addButton, "Сохранить новый товар на сервере");
        toolTip.SetToolTip(nameTextBox, "Название товара, от 2 символов");
        toolTip.SetToolTip(categoryTextBox, "Группа товара в каталоге");
        toolTip.SetToolTip(priceNumeric, "Цена за единицу товара, руб.");
        toolTip.SetToolTip(stockNumeric, "Сколько штук товара есть на складе");
        toolTip.SetToolTip(productsGrid,
            "Список товаров с сервера. Выберите строку, чтобы удалить товар");

        // 2. Серый текст-пример в пустых полях
        nameTextBox.PlaceholderText = "Например: Игрушка для кошек";
        categoryTextBox.PlaceholderText = "Например: Игрушки";

        // 3. Справка по F1 для элемента, на котором стоит курсор
        helpProvider.SetHelpString(nameTextBox,
            "Название товара, как оно указано на упаковке. " +
            "От 2 до 100 символов, должно быть уникальным. " +
            "Например: Игрушка для кошек.");
        helpProvider.SetHelpString(categoryTextBox,
            "Группа товара: Корма, Гигиена, Аксессуары, Игрушки. " +
            "Используйте уже существующие названия групп.");
        helpProvider.SetHelpString(priceNumeric,
            "Цена за единицу товара в рублях: от 1 до 1 000 000.");
        helpProvider.SetHelpString(stockNumeric,
            "Сколько штук товара сейчас на складе: от 0 до 100 000.");
        helpProvider.SetHelpString(productsGrid,
            "Список товаров на сервере. Чтобы обновить его, " +
            "нажмите «Загрузить». Подробнее — меню «Справка».");
    }


    private void userGuideMenuItem_Click(object sender, EventArgs e)
    {
        string path =
            Path.Combine(AppContext.BaseDirectory, "Help", "index.html");
        if (!File.Exists(path))
        {
            ShowWarning("Файл справки не найден:" +
                Environment.NewLine + path);
            return;
        }


        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }


    private void aboutMenuItem_Click(object sender, EventArgs e)
    {
        MessageBox.Show(
            "Зоомагазин «Карась» — управление товарами" + Environment.NewLine +
            $"Версия {Application.ProductVersion}" + Environment.NewLine +
            "Курсовой проект" + Environment.NewLine +
            "Автор: Карась Полина Алексеевна, группа 24-исп-2",
            "О программе", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }



    private void ShowFieldErrors(ValidationProblem? problem)
    {
        if (problem?.Errors is null)
            return;


        var fields = new Dictionary<string, Control>(
            StringComparer.OrdinalIgnoreCase)
        {
            ["Name"] = nameTextBox,
            ["Category"] = categoryTextBox,
            ["Price"] = priceNumeric,
            ["Stock"] = stockNumeric,
        };

        foreach (var (field, messages) in problem.Errors)
        {
            if (fields.TryGetValue(field, out Control? control))
                errorProvider.SetError(control, string.Join(" ", messages));
        }
    }


    private static string FormatValidationErrors(ValidationProblem? problem)
    {
        if (problem?.Errors is null || problem.Errors.Count == 0)
            return "Данные не прошли проверку на сервере.";

        IEnumerable<string> messages =
            problem.Errors.SelectMany(pair => pair.Value);
        return "Исправьте ошибки (поля отмечены красным значком):" +
            Environment.NewLine + string.Join(Environment.NewLine, messages);
    }

    private void SetBusy(bool busy, string status = "")
    {
        loadButton.Enabled = !busy;
        addButton.Enabled = !busy;
        deleteButton.Enabled = !busy;
        cancelButton.Enabled = busy && _loadCts is not null;
        progressBar.Visible = busy;
        if (status.Length > 0)
            statusLabel.Text = status;
    }

    private void SetupGridHeaders()
    {
        SetHeader(nameof(Product.Id), "№");
        SetHeader(nameof(Product.Name), "Название");
        SetHeader(nameof(Product.Category), "Категория");
        SetHeader(nameof(Product.Price), "Цена, руб.");
        SetHeader(nameof(Product.Stock), "Остаток, шт.");
    }

    private void SetHeader(string propertyName, string headerText)
    {
        if (productsGrid.Columns[propertyName] is DataGridViewColumn column)
            column.HeaderText = headerText;
    }

    private static void ShowWarning(string message) =>
        MessageBox.Show(message, "Зоомагазин «Карась»",
            MessageBoxButtons.OK, MessageBoxIcon.Warning);

    private void helpMenuItem_Click(object sender, EventArgs e)
    {

    }
}
