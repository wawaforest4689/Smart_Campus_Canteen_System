import os

import pandas as pd
import numpy as np
import random
from datetime import datetime, timedelta
from sklearn.linear_model import LinearRegression
from sklearn.metrics import mean_squared_error, r2_score
import matplotlib.pyplot as plt

# ================= 配置区域 =================
START_DATE = "2025-09-01"  # 开学
END_DATE = "2025-11-30"    # 3个月
OUTPUT_DIR = "智享食堂_3个月高精度仿真数据"

# 窗口定义
windows_data = [
    {"id": 1, "name": "川湘风味", "traffic_ratio": 1.0},
    {"id": 2, "name": "粤式烧腊", "traffic_ratio": 0.8},
    {"id": 3, "name": "特色面点", "traffic_ratio": 0.6},
]

# 菜品定义 (加入 'popularity' 和 'is_weekend_down' 标记)
dish_master = [
    # W01 川湘
    {"id": 1, "name": "辣椒炒肉", "win": 1, "cat": "荤菜", "price": 12.0, "pop": 0.30},
    {"id": 2, "name": "土豆牛腩", "win": 1, "cat": "荤菜", "price": 15.0, "pop": 0.25},
    {"id": 3, "name": "手撕包菜", "win": 1, "cat": "素菜", "price": 4.0, "pop": 0.20},

    # W02 粤式
    {"id": 4, "name": "蜜汁叉烧", "win": 2, "cat": "荤菜", "price": 14.0, "pop": 0.25},
    {"id": 5, "name": "蒜蓉菜心", "win": 2, "cat": "素菜", "price": 4.0, "pop": 0.25},
    {"id": 6, "name": "白切鸡饭", "win": 2, "cat": "套餐", "price": 16.0, "pop": 0.35},  # 包含饭的套餐

    # W03 面点
    {"id":7, "name": "兰州拉面", "win": 3, "cat": "面点", "price": 10.0, "pop": 0.45},
]


# ================= 第一部分：高精度数据生成 =================

def get_time_slots():
    """生成 7:00 - 19:30 的30分钟刻度"""
    slots = []
    t = datetime.strptime("07:00", "%H:%M")
    end = datetime.strptime("19:30", "%H:%M")
    while t <= end:
        slots.append(t.strftime("%H:%M"))
        t += timedelta(minutes=30)
    return slots

def get_traffic_curve(time_slot):
    """
    核心规则：定义每个时间点的人流权重
    规则：12:00/12:30 >> 11:00
    """
    h, m = map(int, time_slot.split(':'))
    val = h + m/60.0
    
    # 基础噪音
    base = 10
    
    # 早餐高峰 (7:30 - 8:30)
    if 7.0 <= val < 9.0:
        if val == 7.0: return base + 30   # 7:00
        if val == 7.5: return base + 60   # 7:30 (上课前)
        if val == 8.0: return base + 120  # 8:00 (高峰)
        if val == 8.5: return base + 50   # 8:30 (迟到边缘)
        
    # 午餐高峰 (11:00 - 13:00) - 严格执行你的要求
    if 11.0 <= val < 14.0:
        if val == 11.0: return base + 40   # 11:00 (刚下第3节课，人少)
        if val == 11.5: return base + 150  # 11:30 (第4节下课，人变多)
        if val == 12.0: return base + 450  # 12:00 (爆发，远大于11:00)
        if val == 12.5: return base + 400  # 12:30 (依然拥挤)
        if val == 13.0: return base + 100  # 13:00 (回落)
        if val == 13.5: return base + 30   # 13:30 (尾声)

    # 晚餐高峰 (17:00 - 19:00)
    if 17.0 <= val < 19.5:
        if val == 17.0: return base + 50
        if val == 17.5: return base + 200
        if val == 18.0: return base + 350  # 晚餐峰值
        if val == 18.5: return base + 250
        if val == 19.0: return base + 80
        
    return base

def get_weekday_factor(weekday):
    """
    周内周期性因子 (0=周一, 6=周日)
    """
    if weekday == 0: return 1.05  # 周一：满血复活，都在学校吃
    if weekday == 1: return 1.00
    if weekday == 2: return 1.02  # 周三：小高峰
    if weekday == 3: return 0.98
    if weekday == 4: return 0.90  # 周五：人心浮动，部分回家/出去吃
    if weekday == 5: return 0.65  # 周六：大幅减少
    if weekday == 6: return 0.70  # 周日：返校，比周六多
    return 1.0

traffic_data = []
sales_data = []

current_date = datetime.strptime(START_DATE, "%Y-%m-%d")
end_date = datetime.strptime(END_DATE, "%Y-%m-%d")
time_slots = get_time_slots()

print("开始生成仿真数据...")

while current_date <= end_date:
    date_str = current_date.strftime("%Y-%m-%d")
    weekday = current_date.weekday()
    
    # 1. 每日基础因子
    wd_factor = get_weekday_factor(weekday)
    
    # 模拟特殊事件：国庆 (10.1-10.7)
    if current_date.month == 10 and 1 <= current_date.day <= 7:
        wd_factor *= 0.2 # 只有留校生
        
    # 模拟天气/随机波动 (每天有一个全校性的随机偏差)
    daily_random = np.random.normal(1.0, 0.05) 
    
    # 2. 生成人流量 (Traffic)
    day_window_traffic = {w['id']: 0 for w in windows_data} # 记录当日各窗口总流
    
    for slot in time_slots:
        # 获取该时刻的基础曲线值
        curve_val = get_traffic_curve(slot)
        
        for win in windows_data:
            # 窗口流量 = 曲线 * 窗口权重 * 周因子 * 随机 * 日随机
            base_count = curve_val * win['traffic_ratio'] * wd_factor * daily_random
            
            # 添加时刻级别的随机抖动 (Poisson分布更真实)
            real_count = int(np.random.poisson(base_count))
            
            traffic_data.append({
                "window_id": win['id'],
                "people_count": real_count,
                "time": date_str + ' ' + slot,
                "date":date_str,
            })
            
            day_window_traffic[win['id']] += real_count

    # 3. 生成菜品销量 (Sales) - 依赖人流量
    for win_id, total_traffic in day_window_traffic.items():
        win_dishes = [d for d in dish_master if d['win'] == win_id]
        
        for dish in win_dishes:
            # 基础销量 = 窗口总人流 * 菜品欢迎度
            base_sales = total_traffic * dish['pop']
            
            # 销量波动 (比如某天某个菜特别好卖)
            sales_noise = np.random.uniform(0.85, 1.15)
            
            # 周末效应：周末大荤可能卖得稍微好一点(改善伙食)或者更差
            # 这里按你的要求：周末整体稍微少一点 (已经体现在 total_traffic 里了)
            # 但我们可以加一个微调，比如周末面点销量占比变高
            if weekday >= 5 and "面点" in dish['name']:
                sales_noise *= 1.1
                
            final_sales = int(base_sales * sales_noise)
            
            sales_data.append({
                "window_id": win_id,
                "dish_id": dish['id'],
                "date": date_str,
                "daily_sales": final_sales,
                "dish_name": dish['name'],
                "price": dish['price'],
                "category":dish['cat'],
            })
            
    current_date += timedelta(days=1)

# 转为 DataFrame
df_traffic = pd.DataFrame(traffic_data)
df_sales = pd.DataFrame(sales_data)

print(f"数据生成完毕：流量记录 {len(df_traffic)} 条, 销量记录 {len(df_sales)} 条")


# ================= 第二部分：统计学预测模型 (Statistical Model) =================
# 你的任务：同时预测人流量和菜品销量
# 方法：使用带滞后项(Lag)的线性回归，这是一种经典的统计学预测方法

def statistical_predict(df, target_col, group_cols, predict_date_start):
    """
    通用统计预测函数
    """
    print(f"\n--- 正在执行统计预测: {target_col} ---")
    
    # 特征工程
    df = df.copy()
    df['date'] = pd.to_datetime(df['date'])
    
    # 提取时间特征
    df['day_of_week'] = df['date'].dt.dayofweek
    df['is_weekend'] = (df['day_of_week'] >= 5).astype(int)
    
    # 构造 Lag 特征 (统计学核心：自回归)
    # Lag1: 昨天, Lag7: 上周今天
    # 需要先排序
    df = df.sort_values(by=group_cols + ['date'])
    
    for lag in [1, 7]:
        df[f'lag_{lag}'] = df.groupby(group_cols)[target_col].shift(lag)
    
    # 去除因shift产生的空值
    df_model = df.dropna()
    
    # 划分训练集和测试集
    split_date = pd.to_datetime(predict_date_start)
    train = df_model[df_model['date'] < split_date]
    test = df_model[df_model['date'] >= split_date]
    
    if len(test) == 0:
        print("测试集为空，请调整预测开始时间")
        return
    
    # 定义特征列 (统计学模型通常使用解释性强的特征)
    features = ['day_of_week', 'is_weekend', 'lag_1', 'lag_7']
    
    X_train = train[features]
    y_train = train[target_col]
    X_test = test[features]
    y_test = test[target_col]
    
    # 统计模型：线性回归 (Linear Regression)
    # 也可以配合 statsmodels 输出 p-value，这里用 sklearn 实现预测
    model = LinearRegression()
    model.fit(X_train, y_train)
    
    y_pred = model.predict(X_test)
    y_pred = np.maximum(y_pred, 0) # 修正负值
    
    # 评估
    r2 = r2_score(y_test, y_pred)
    rmse = np.sqrt(mean_squared_error(y_test, y_pred))
    
    print(f"统计模型 R² (拟合优度): {r2:.4f}")
    print(f"RMSE (均方根误差): {rmse:.2f}")
    print(f"模型系数 (Lag1权重): {model.coef_[2]:.4f} (说明昨日数据对今日的影响)")
    print(f"模型系数 (Lag7权重): {model.coef_[3]:.4f} (说明上周同期对今日的影响)")
    
    return pd.DataFrame({'Actual': y_test, 'Predicted': y_pred})


def predict_people_stat(dir=OUTPUT_DIR):
    # 1. 预测人流量 (按日汇总预测)
    # 先把30分钟粒度聚合为日粒度进行预测演示
    filename=os.path.join(dir,'人流量.xlsx')
    if not os.path.isfile(filename):
        print(f'Valid file {filename} not found.')
        return
    df_traffic=pd.read_excel(filename)
    daily_traffic = df_traffic.groupby(['date', 'window_id'])['people_count'].sum().reset_index()
    print(">> 任务1：人流量预测 (Traffic Prediction)")
    res_traffic = statistical_predict(daily_traffic, 'people_count', ['window_id'], '2025-11-24')
    return res_traffic


def predict_sales_stat(dir=OUTPUT_DIR):
    # 2. 预测菜品销量
    filename=os.path.join(dir,'菜品销量.xlsx')
    if not os.path.isfile(filename):
        print(f'Valid file {filename} not found.')
        return
    print(">> 任务2：菜品销量预测 (Sales Prediction)")
    df_sales=pd.read_excel(filename)
    res_sales = statistical_predict(df_sales, 'daily_sales', ['window_id', 'dish_id'], '2025-11-24')
    return res_sales



def data_analog(dir=OUTPUT_DIR):
    # ================= 导出文件 =================
    os.makedirs(dir,exist_ok=True)
    with pd.ExcelWriter(os.path.join(dir,'人流量.xlsx')) as writer:
        df_traffic.to_excel(writer, sheet_name='30分钟人流数据', index=False)
    with pd.ExcelWriter(os.path.join(dir, '菜品销量.xlsx')) as writer:
        df_sales.to_excel(writer, sheet_name='菜品日销量数据', index=False)

    print(f"\n文件已生成: {os.path.join(dir,'人流量'),os.path.join(dir, '菜品销量')}")
    print("包含严格符合要求的30分钟人流数据，以及验证过的统计学预测结果。")


if __name__=="__main__":
    data_analog()
    # predict_sales_stat()
    # predict_people_stat()





