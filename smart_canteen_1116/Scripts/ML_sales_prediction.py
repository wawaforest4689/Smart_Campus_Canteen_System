"""
智享食堂菜品销量预测系统
预测未来7天的菜品销量
"""

import pandas as pd
import numpy as np
import matplotlib.pyplot as plt
import os
from datetime import datetime, timedelta
import warnings
warnings.filterwarnings('ignore')

# 设置中文字体
plt.rcParams['font.sans-serif'] = ['SimHei', 'Microsoft YaHei']
plt.rcParams['axes.unicode_minus'] = False

# 尝试导入机器学习库
try:
    import xgboost as xgb
    XGBOOST_AVAILABLE = True
except ImportError:
    XGBOOST_AVAILABLE = False
    print("警告: XGBoost未安装，将使用其他模型")

try:
    import lightgbm as lgb
    LIGHTGBM_AVAILABLE = True
except ImportError:
    LIGHTGBM_AVAILABLE = False
    print("警告: LightGBM未安装，将使用其他模型")

from sklearn.ensemble import RandomForestRegressor
from sklearn.linear_model import LinearRegression
from sklearn.metrics import mean_squared_error, mean_absolute_error, r2_score
from sklearn.preprocessing import LabelEncoder

# ==================== 数据加载 ====================
def load_data(dir='智享食堂_3个月高精度仿真数据'):
    """加载Excel数据"""
    print("=" * 60)
    print("1. 加载数据...")
    print("=" * 60)

    filename=os.path.join(dir,'菜品销量.xlsx')
    if not os.path.isfile(filename):
        print(f'Valid file {filename} not found.')
        return
    
    # 读取第一个工作表（菜品销量数据）
    sales_df = pd.read_excel(filename)
    
    # 转换日期格式
    sales_df['date'] = pd.to_datetime(sales_df['date'])
    
    # 筛选日期范围
    start_date = pd.to_datetime('2025-09-01')
    end_date = pd.to_datetime('2025-11-30')
    sales_df = sales_df[(sales_df['date'] >= start_date) & (sales_df['date'] <= end_date)].copy()
    
    print(f"   销量数据: {len(sales_df)} 条记录")
    print(f"   日期范围: {sales_df['date'].min()} 至 {sales_df['date'].max()}")
    print(f"   窗口: {sales_df['window_id'].unique()}")
    print(f"   菜品数: {sales_df['dish_id'].nunique()}")
    
    return sales_df

# ==================== 特征工程 ====================
def create_time_features(df):
    """创建时间特征"""
    df = df.copy()
    df['weekday'] = df['date'].dt.dayofweek  # 0=周一, 6=周日
    df['is_weekend'] = (df['weekday'] >= 5).astype(int)
    df['day_of_month'] = df['date'].dt.day
    df['month'] = df['date'].dt.month
    df['is_month_start'] = (df['day_of_month'] <= 3).astype(int)
    df['is_month_end'] = (df['day_of_month'] >= 28).astype(int)
    
    # 星期几的one-hot编码
    weekday_dummies = pd.get_dummies(df['weekday'], prefix='weekday')
    df = pd.concat([df, weekday_dummies], axis=1)
    
    return df

def create_lag_features(df):
    """创建历史销量特征"""
    df = df.copy()
    df = df.sort_values(['window_id', 'dish_id', 'date'])
    
    # 按窗口和菜品分组
    grouped = df.groupby(['window_id', 'dish_id'])
    
    # lag1: 昨日销量
    df['lag1'] = grouped['daily_sales'].shift(1)
    
    # lag2: 前日销量
    df['lag2'] = grouped['daily_sales'].shift(2)
    
    # lag7: 上周同期销量
    df['lag7'] = grouped['daily_sales'].shift(7)
    
    # lag14: 两周前同期销量
    df['lag14'] = grouped['daily_sales'].shift(14)
    
    # 过去3天平均销量
    df['avg_3d'] = grouped['daily_sales'].shift(1).rolling(window=3, min_periods=1).mean()
    
    # 过去7天平均销量
    df['avg_7d'] = grouped['daily_sales'].shift(1).rolling(window=7, min_periods=1).mean()
    
    # 过去14天平均销量
    df['avg_14d'] = grouped['daily_sales'].shift(1).rolling(window=14, min_periods=1).mean()
    
    # 过去3天标准差
    df['std_3d'] = grouped['daily_sales'].shift(1).rolling(window=3, min_periods=1).std().fillna(0)
    
    return df

def create_dish_features(df):
    """创建菜品固有特征"""
    df = df.copy()
    
    # 菜品分类编码（如果存在category列）
    if 'category' in df.columns:
        le_category = LabelEncoder()
        df['category_encoded'] = le_category.fit_transform(df['category'])
        
        # 菜品分类one-hot编码
        category_dummies = pd.get_dummies(df['category'], prefix='category')
        df = pd.concat([df, category_dummies], axis=1)
    else:
        # 如果没有category列，创建一个默认值
        df['category_encoded'] = 0
    
    # 窗口类型编码
    window_type_map = {
        'W01': 0,
        'W02': 1,
        'W03': 2
    }
    df['window_encoded'] = df['window_id'].map(window_type_map)
    
    # 菜品ID编码
    le_dish = LabelEncoder()
    df['dish_encoded'] = le_dish.fit_transform(df['dish_id'])
    
    # 如果存在selling_price列，使用它；否则创建默认值
    if 'selling_price' not in df.columns:
        df['selling_price'] = 10  # 默认价格
    
    return df

def create_all_features(sales_df):
    """创建所有特征"""
    # 时间特征
    df = create_time_features(sales_df)
    
    # 历史销量特征
    df = create_lag_features(df)
    
    # 菜品特征
    df = create_dish_features(df)
    
    return df

# ==================== 数据划分 ====================
def split_data(df, train_ratio=0.8):
    """划分训练集和测试集"""
    df = df.sort_values(['window_id', 'dish_id', 'date'])
    
    # 按日期排序后划分
    dates = sorted(df['date'].unique())
    split_idx = int(len(dates) * train_ratio)
    train_end_date = dates[split_idx - 1]
    
    train_df = df[df['date'] <= train_end_date].copy()
    test_df = df[df['date'] > train_end_date].copy()
    
    return train_df, test_df, train_end_date

# ==================== 特征选择 ====================
def get_feature_columns():
    """获取特征列名"""
    base_features = [
        # 历史销量特征
        'lag1', 'lag2', 'lag7', 'lag14', 'avg_3d', 'avg_7d', 'avg_14d', 'std_3d',
        # 时间特征
        'weekday', 'is_weekend', 'day_of_month', 'month', 'is_month_start', 'is_month_end',
        # 菜品特征
        'selling_price', 'category_encoded', 'window_encoded', 'dish_encoded',
    ]
    
    # 添加星期几的one-hot编码
    weekday_features = [f'weekday_{i}' for i in range(7)]
    base_features.extend(weekday_features)
    
    # 添加菜品分类的one-hot编码（需要动态获取）
    # category_features = [col for col in df.columns if col.startswith('category_')]
    
    return base_features

# ==================== 模型训练和预测 ====================
def train_and_predict(model_name, X_train, y_train, X_test, **kwargs):
    """训练模型并预测"""
    if model_name == 'xgb' and XGBOOST_AVAILABLE:
        model = xgb.XGBRegressor(
            n_estimators=200,
            max_depth=6,
            learning_rate=0.05,
            random_state=42,
            **kwargs
        )
    elif model_name == 'lgb' and LIGHTGBM_AVAILABLE:
        model = lgb.LGBMRegressor(
            n_estimators=200,
            max_depth=6,
            learning_rate=0.05,
            random_state=42,
            verbose=-1,
            **kwargs
        )
    elif model_name == 'rf':
        model = RandomForestRegressor(
            n_estimators=200,
            max_depth=10,
            random_state=42,
            **kwargs
        )
    elif model_name == 'lr':
        model = LinearRegression(**kwargs)
    else:
        # 默认使用随机森林
        model = RandomForestRegressor(n_estimators=200, max_depth=10, random_state=42)
    
    model.fit(X_train, y_train)
    y_pred = model.predict(X_test)
    
    # 确保预测值非负
    y_pred = np.maximum(y_pred, 0)
    
    return y_pred, model

# ==================== 评估指标 ====================
def calculate_metrics(y_true, y_pred):
    """计算评估指标"""
    y_true = np.array(y_true)
    y_pred = np.array(y_pred)
    
    # RMSE
    rmse = np.sqrt(mean_squared_error(y_true, y_pred))
    
    # MAE
    mae = mean_absolute_error(y_true, y_pred)
    
    # MAPE
    mask = y_true != 0
    if mask.sum() > 0:
        mape = np.mean(np.abs((y_true[mask] - y_pred[mask]) / y_true[mask])) * 100
    else:
        mape = np.nan
    
    # R²
    r2 = r2_score(y_true, y_pred)
    
    return {
        'RMSE': rmse,
        'MAE': mae,
        'MAPE': mape,
        'R2': r2
    }

# ==================== 可视化 ====================
def plot_model_comparison(results):
    """绘制模型对比图"""
    fig, axes = plt.subplots(2, 2, figsize=(15, 12))
    fig.suptitle('模型性能对比', fontsize=16, fontweight='bold')
    
    model_names = list(results.keys())
    metrics = ['RMSE', 'MAE', 'MAPE', 'R2']
    
    for idx, metric in enumerate(metrics):
        ax = axes[idx // 2, idx % 2]
        values = [results[m]['metrics'][metric] for m in model_names]
        
        bars = ax.bar(model_names, values, color=plt.cm.viridis(np.linspace(0, 1, len(model_names))))
        ax.set_title(f'{metric} 对比', fontsize=12, fontweight='bold')
        ax.set_ylabel(metric)
        ax.grid(axis='y', alpha=0.3)
        
        # 添加数值标签
        for bar in bars:
            height = bar.get_height()
            if metric == 'R2':
                ax.text(bar.get_x() + bar.get_width()/2., height,
                       f'{height:.4f}', ha='center', va='bottom', fontsize=9)
            elif metric == 'MAPE':
                ax.text(bar.get_x() + bar.get_width()/2., height,
                       f'{height:.2f}%', ha='center', va='bottom', fontsize=9)
            else:
                ax.text(bar.get_x() + bar.get_width()/2., height,
                       f'{height:.2f}', ha='center', va='bottom', fontsize=9)
        
        plt.setp(ax.xaxis.get_majorticklabels(), rotation=45, ha='right')
    
    plt.tight_layout()
    plt.savefig('模型性能对比.png', dpi=300, bbox_inches='tight')
    print("   已保存: 模型性能对比.png")
    plt.close()

def plot_prediction_vs_actual(test_df, y_test, y_pred, model_name):
    """绘制预测值vs实际值对比图"""
    fig, axes = plt.subplots(2, 1, figsize=(15, 10))
    fig.suptitle(f'{model_name} - 预测值 vs 实际值', fontsize=16, fontweight='bold')
    
    # 转换为numpy数组
    y_test = np.array(y_test)
    y_pred = np.array(y_pred)
    
    # 散点图
    ax1 = axes[0]
    ax1.scatter(y_test, y_pred, alpha=0.6, s=50)
    min_val = min(min(y_test), min(y_pred))
    max_val = max(max(y_test), max(y_pred))
    ax1.plot([min_val, max_val], [min_val, max_val], 'r--', lw=2, label='完美预测线')
    ax1.set_xlabel('实际销量', fontsize=12)
    ax1.set_ylabel('预测销量', fontsize=12)
    ax1.set_title('预测值 vs 实际值散点图', fontsize=12, fontweight='bold')
    ax1.legend()
    ax1.grid(alpha=0.3)
    
    # 时间序列对比
    ax2 = axes[1]
    test_dates = test_df['date'].values
    # 按日期排序
    sort_idx = np.argsort(test_dates)
    ax2.plot(test_dates[sort_idx], y_test[sort_idx], 'o-', label='实际销量', linewidth=2, markersize=4)
    ax2.plot(test_dates[sort_idx], y_pred[sort_idx], 's-', label='预测销量', linewidth=2, markersize=4)
    ax2.set_xlabel('日期', fontsize=12)
    ax2.set_ylabel('销量', fontsize=12)
    ax2.set_title('时间序列对比', fontsize=12, fontweight='bold')
    ax2.legend()
    ax2.grid(alpha=0.3)
    plt.setp(ax2.xaxis.get_majorticklabels(), rotation=45, ha='right')
    
    plt.tight_layout()
    plt.savefig(f'{model_name}_预测对比.png', dpi=300, bbox_inches='tight')
    print(f"   已保存: {model_name}_预测对比.png")
    plt.close()

def plot_future_predictions(predictions_df):
    """绘制未来7天的预测结果"""
    fig, axes = plt.subplots(3, 1, figsize=(16, 12))
    fig.suptitle('未来7天菜品销量预测 (2025-12-1 至 2025-12-7)', fontsize=16, fontweight='bold')
    
    windows = [1, 2, 3]
    colors = ['#1f77b4', '#ff7f0e', '#2ca02c']
    
    for idx, window in enumerate(windows):
        ax = axes[idx]
        window_data = predictions_df[predictions_df['window_id'] == window]
        
        for dish_id in window_data['dish_id'].unique():
            dish_data = window_data[window_data['dish_id'] == dish_id].sort_values('date')
            # 如果有name列就使用，否则只用dish_id
            if 'name' in dish_data.columns:
                dish_name = dish_data['name'].iloc[0]
                label = f"{dish_id} - {dish_name}"
            else:
                label = f"{dish_id}"
            ax.plot(dish_data['date'], dish_data['预测销量'], 
                   marker='o', linewidth=2, markersize=8, label=label)
        
        ax.set_title(f'{window} 窗口预测', fontsize=12, fontweight='bold')
        ax.set_xlabel('日期', fontsize=11)
        ax.set_ylabel('预测销量', fontsize=11)
        ax.legend(loc='best', fontsize=9)
        ax.grid(alpha=0.3)
        plt.setp(ax.xaxis.get_majorticklabels(), rotation=45, ha='right')
    
    plt.tight_layout()
    plt.savefig('未来7天销量预测.png', dpi=300, bbox_inches='tight')
    print("   已保存: 未来7天销量预测.png")
    plt.close()

def plot_dish_trends(predictions_df):
    """绘制每个菜品的预测趋势"""
    dishes = predictions_df['dish_id'].unique()
    n_dishes = len(dishes)
    
    cols = 3
    rows = (n_dishes + cols - 1) // cols
    
    fig, axes = plt.subplots(rows, cols, figsize=(18, 6 * rows))
    fig.suptitle('各菜品未来7天销量预测趋势', fontsize=16, fontweight='bold')
    
    axes = axes.flatten() if rows > 1 else [axes] if cols == 1 else axes
    
    for idx, dish_id in enumerate(dishes):
        ax = axes[idx]
        dish_data = predictions_df[predictions_df['dish_id'] == dish_id].sort_values('date')
        window_id = dish_data['window_id'].iloc[0]
        # 如果有name列就使用，否则只用dish_id
        if 'name' in dish_data.columns:
            dish_name = dish_data['name'].iloc[0]
            title = f'{window_id} - {dish_id}: {dish_name}'
        else:
            title = f'{window_id} - {dish_id}'
        
        ax.plot(dish_data['date'], dish_data['预测销量'], 
               marker='o', linewidth=2.5, markersize=10, color=plt.cm.tab10(idx))
        ax.fill_between(dish_data['date'], dish_data['预测销量'], alpha=0.3, color=plt.cm.tab10(idx))
        ax.set_title(title, fontsize=11, fontweight='bold')
        ax.set_xlabel('日期', fontsize=10)
        ax.set_ylabel('预测销量', fontsize=10)
        ax.grid(alpha=0.3)
        plt.setp(ax.xaxis.get_majorticklabels(), rotation=45, ha='right')
    
    # 隐藏多余的子图
    for idx in range(n_dishes, len(axes)):
        axes[idx].axis('off')
    
    plt.tight_layout()
    plt.savefig('各菜品预测趋势.png', dpi=300, bbox_inches='tight')
    print("   已保存: 各菜品预测趋势.png")
    plt.close()

# ==================== 预测未来 ====================
def create_future_features(last_date, train_df, n_days=7):
    """为未来日期创建特征"""
    future_dates = pd.date_range(start=last_date + timedelta(days=1), periods=n_days, freq='D')
    
    # 获取所有窗口和菜品组合（根据实际存在的列）
    base_cols = ['window_id', 'dish_id']
    optional_cols = ['name', 'category', 'selling_price']
    
    for col in optional_cols:
        if col in train_df.columns:
            base_cols.append(col)
    
    combinations = train_df[base_cols].drop_duplicates()
    
    future_data = []
    for date in future_dates:
        for _, row in combinations.iterrows():
            future_row = row.to_dict()
            future_row['date'] = date
            future_row['daily_sales'] = 0  # 待预测
            future_data.append(future_row)
    
    future_df = pd.DataFrame(future_data)
    
    # 如果缺少某些列，添加默认值
    if 'category' not in future_df.columns:
        future_df['category'] = '未知'
    if 'selling_price' not in future_df.columns:
        future_df['selling_price'] = 10
    
    # 创建特征
    future_df = create_time_features(future_df)
    future_df = create_dish_features(future_df)
    
    # 初始化所有lag特征列为0（确保列存在）
    lag_features = ['lag1', 'lag2', 'lag7', 'lag14', 'avg_3d', 'avg_7d', 'avg_14d', 'std_3d']
    for feat in lag_features:
        if feat not in future_df.columns:
            future_df[feat] = 0.0
    
    # 获取历史数据用于构建lag特征
    for idx, row in future_df.iterrows():
        window_id = row['window_id']
        dish_id = row['dish_id']
        date = row['date']
        
        # 获取该菜品的历史数据
        dish_history = train_df[(train_df['window_id'] == window_id) & 
                               (train_df['dish_id'] == dish_id)].sort_values('date')
        
        if len(dish_history) > 0:
            # lag1: 最后一天
            future_df.loc[idx, 'lag1'] = dish_history.iloc[-1]['daily_sales']
            
            # lag2: 倒数第二天
            if len(dish_history) > 1:
                future_df.loc[idx, 'lag2'] = dish_history.iloc[-2]['daily_sales']
            
            # lag7: 一周前
            week_ago = date - timedelta(days=7)
            week_ago_data = dish_history[dish_history['date'] == week_ago]
            if len(week_ago_data) > 0:
                future_df.loc[idx, 'lag7'] = week_ago_data.iloc[0]['daily_sales']
            
            # lag14: 两周前
            two_weeks_ago = date - timedelta(days=14)
            two_weeks_ago_data = dish_history[dish_history['date'] == two_weeks_ago]
            if len(two_weeks_ago_data) > 0:
                future_df.loc[idx, 'lag14'] = two_weeks_ago_data.iloc[0]['daily_sales']
            
            # 平均值
            if len(dish_history) >= 3:
                future_df.loc[idx, 'avg_3d'] = dish_history.tail(3)['daily_sales'].mean()
            if len(dish_history) >= 7:
                future_df.loc[idx, 'avg_7d'] = dish_history.tail(7)['daily_sales'].mean()
            if len(dish_history) >= 14:
                future_df.loc[idx, 'avg_14d'] = dish_history.tail(14)['daily_sales'].mean()
            
            # 标准差
            if len(dish_history) >= 3:
                std_val = dish_history.tail(3)['daily_sales'].std()
                future_df.loc[idx, 'std_3d'] = std_val if not pd.isna(std_val) else 0.0
    
    # 填充缺失值
    future_df = future_df.fillna(0)
    
    return future_df

# ==================== 主函数 ====================
def main():
    print("=" * 60)
    print("智享食堂菜品销量预测系统")
    print("=" * 60)
    
    # 1. 加载数据
    sales_df = load_data()
    
    # 2. 特征工程
    print("\n" + "=" * 60)
    print("2. 特征工程...")
    print("=" * 60)
    df = create_all_features(sales_df)
    print(f"   特征工程完成，总特征数: {len(df.columns)}")
    
    # 3. 数据划分
    print("\n" + "=" * 60)
    print("3. 数据划分...")
    print("=" * 60)
    train_df, test_df, train_end_date = split_data(df, train_ratio=0.8)
    print(f"   训练集: {len(train_df)} 条记录 (至 {train_end_date.date()})")
    print(f"   测试集: {len(test_df)} 条记录 (从 {(train_end_date + timedelta(days=1)).date()})")
    
    # 4. 准备特征和标签
    print("\n" + "=" * 60)
    print("4. 准备特征和标签...")
    print("=" * 60)
    
    base_features = get_feature_columns()
    category_features = [col for col in df.columns if col.startswith('category_') and col != 'category_encoded']
    all_features = base_features + category_features
    
    available_features = [f for f in all_features if f in df.columns]
    
    X_train = train_df[available_features].fillna(0)
    X_test = test_df[available_features].fillna(0)
    y_train = train_df['daily_sales']
    y_test = test_df['daily_sales']
    
    print(f"   特征数: {len(available_features)}")
    
    # 5. 模型训练和评估
    print("\n" + "=" * 60)
    print("5. 模型训练和评估...")
    print("=" * 60)
    
    results = {}
    models_to_train = []
    
    if XGBOOST_AVAILABLE:
        models_to_train.append(('xgb', 'XGBoost'))
    if LIGHTGBM_AVAILABLE:
        models_to_train.append(('lgb', 'LightGBM'))
    models_to_train.extend([('rf', '随机森林'), ('lr', '线性回归')])
    
    for model_code, model_name in models_to_train:
        print(f"\n   训练 {model_name}...")
        y_pred, model = train_and_predict(model_code, X_train, y_train, X_test)
        metrics = calculate_metrics(y_test, y_pred)
        results[model_name] = {
            'metrics': metrics,
            'predictions': y_pred,
            'model': model
        }
        print(f"     RMSE: {metrics['RMSE']:.2f}, MAE: {metrics['MAE']:.2f}, MAPE: {metrics['MAPE']:.2f}%, R²: {metrics['R2']:.4f}")
    
    # 6. 模型对比可视化
    print("\n" + "=" * 60)
    print("6. 生成模型对比图表...")
    print("=" * 60)
    plot_model_comparison(results)
    
    # 7. 选择最佳模型
    print("\n" + "=" * 60)
    print("7. 选择最佳模型...")
    print("=" * 60)
    best_model_name = min(results.keys(), key=lambda k: results[k]['metrics']['RMSE'])
    best_model = results[best_model_name]['model']
    best_predictions = results[best_model_name]['predictions']
    print(f"   最佳模型: {best_model_name}")
    print(f"   RMSE: {results[best_model_name]['metrics']['RMSE']:.2f}")
    print(f"   MAE: {results[best_model_name]['metrics']['MAE']:.2f}")
    print(f"   MAPE: {results[best_model_name]['metrics']['MAPE']:.2f}%")
    print(f"   R²: {results[best_model_name]['metrics']['R2']:.4f}")
    
    # 绘制最佳模型的预测对比图
    plot_prediction_vs_actual(test_df, y_test, best_predictions, best_model_name)
    
    # 8. 预测未来7天
    print("\n" + "=" * 60)
    print("8. 预测未来7天 (2025-12-1 至 2025-12-7)...")
    print("=" * 60)
    
    last_date = df['date'].max()
    future_df = create_future_features(last_date, train_df, n_days=7)
    
    # 准备未来数据的特征（只使用存在的特征）
    future_available_features = [f for f in available_features if f in future_df.columns]
    X_future = future_df[future_available_features].fillna(0)
    
    # 如果某些特征在未来数据中不存在，用0填充
    missing_features = [f for f in available_features if f not in future_df.columns]
    if missing_features:
        print(f"   警告: 未来数据中缺少特征 {missing_features}，将使用0填充")
        for feat in missing_features:
            X_future[feat] = 0
    
    # 确保特征顺序一致
    X_future = X_future[available_features]
    
    # 使用最佳模型预测
    future_predictions = best_model.predict(X_future)
    future_predictions = np.maximum(future_predictions, 0)  # 确保非负
    
    # 创建预测结果DataFrame（根据实际存在的列）
    result_cols = ['window_id', 'dish_id', 'date']
    optional_cols = ['name', 'category', 'selling_price']
    
    for col in optional_cols:
        if col in future_df.columns:
            result_cols.append(col)
    
    predictions_df = future_df[result_cols].copy()
    predictions_df['预测销量'] = future_predictions.astype(int)
    
    print(f"   预测完成，共 {len(predictions_df)} 条记录")
    
    # 9. 保存预测结果到Excel
    print("\n" + "=" * 60)
    print("9. 保存预测结果...")
    print("=" * 60)
    
    output_filename = '未来7天销量预测.xlsx'
    with pd.ExcelWriter(output_filename, engine='openpyxl') as writer:
        predictions_df.to_excel(writer, sheet_name='预测结果', index=False)
        
        # 添加汇总表
        groupby_cols = ['window_id', 'dish_id']
        if 'name' in predictions_df.columns:
            groupby_cols.append('name')
        
        summary = predictions_df.groupby(groupby_cols).agg({
            '预测销量': ['sum', 'mean', 'min', 'max']
        }).round(2)
        summary.columns = ['总销量', '平均销量', '最小销量', '最大销量']
        summary = summary.reset_index()
        summary.to_excel(writer, sheet_name='汇总统计', index=False)
    
    print(f"   已保存: {output_filename}")
    
    # 10. 生成可视化图表
    print("\n" + "=" * 60)
    print("10. 生成可视化图表...")
    print("=" * 60)
    plot_future_predictions(predictions_df)
    plot_dish_trends(predictions_df)
    
    # 11. 打印摘要
    print("\n" + "=" * 60)
    print("预测结果摘要")
    print("=" * 60)
    print(f"\n最佳模型: {best_model_name}")
    print(f"\n未来7天预测统计:")
    print(f"  总预测销量: {predictions_df['预测销量'].sum():.0f}")
    print(f"  平均每日销量: {predictions_df['预测销量'].mean():.2f}")
    print(f"  最大单日销量: {predictions_df['预测销量'].max():.0f}")
    print(f"  最小单日销量: {predictions_df['预测销量'].min():.0f}")
    
    print(f"\n按窗口统计:")
    for window in predictions_df['window_id'].unique():
        window_data = predictions_df[predictions_df['window_id'] == window]
        print(f"  {window}: 总销量 {window_data['预测销量'].sum():.0f}, 平均 {window_data['预测销量'].mean():.2f}")
    
    print(f"\n所有结果已保存:")
    print(f"  - Excel文件: {output_filename}")
    print(f"  - 模型对比图: 模型性能对比.png")
    print(f"  - 预测对比图: {best_model_name}_预测对比.png")
    print(f"  - 未来预测图: 未来7天销量预测.png")
    print(f"  - 菜品趋势图: 各菜品预测趋势.png")

if __name__ == '__main__':
    main()

